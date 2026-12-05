using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ColdStore.Domain.Billing;
using ColdStore.Infrastructure.Services;
using ColdStore.IntegrationTests.Infrastructure;
using Npgsql;

namespace ColdStore.IntegrationTests;

/// <summary>Attacks a tenant's own user could try: other tenants' ids, forged tokens, injection, missing headers.</summary>
public class SecurityTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan Pkt = TimeSpan.FromHours(5);
    private static Task<T> Read<T>(HttpResponseMessage res) => TenantWorldExtensions.Read<T>(res);

    [Fact]
    public async Task Every_table_with_a_tenant_id_has_forced_row_level_security()
    {
        await using var conn = new NpgsqlConnection(api.AppConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("""
            SELECT c.relname, c.relrowsecurity, c.relforcerowsecurity
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            JOIN pg_attribute a ON a.attrelid = c.oid AND a.attname = 'tenant_id' AND NOT a.attisdropped
            WHERE n.nspname = 'public' AND c.relkind = 'r'
            ORDER BY c.relname
            """, conn);
        var tables = new List<(string Name, bool Rls, bool Forced)>();
        await using (var r = await cmd.ExecuteReaderAsync())
            while (await r.ReadAsync()) tables.Add((r.GetString(0), r.GetBoolean(1), r.GetBoolean(2)));

        Assert.True(tables.Count >= 20, $"Only {tables.Count} tenant tables found");
        // users is the one deliberate exception: login must find a user before the tenant is known (ADR 0003).
        var unprotected = tables.Where(t => t.Name != "users" && !(t.Rls && t.Forced)).Select(t => t.Name).ToList();
        Assert.Empty(unprotected);
    }

    [Fact]
    public async Task Another_tenant_gets_not_found_for_every_kind_of_record()
    {
        var a = await api.CreateWorldAsync();
        (await a.Client.PostAsJsonAsync("/api/rates", new SaveStorageRateRequest("Potato", 300m, RateBasis.PerSeason))).EnsureSuccessStatusCode();
        var inward = await Read<InwardPassDto>(await a.PostInwardAsync(a.Inward((a.Chamber2, 100)) with { ReceivedAt = new DateTimeOffset(2026, 10, 1, 9, 0, 0, Pkt) }));
        var outward = await Read<OutwardPassDto>(await a.PostOutwardAsync(a.Outward((inward.LotId, a.Chamber2, 10)) with { DispatchedAt = new DateTimeOffset(2026, 11, 2, 9, 0, 0, Pkt), OverrideDues = true, OverrideReason = "Invoice at month end" }));
        var hold = await Read<ReservationDto>(await a.Client.PostAsJsonAsync("/api/reservations", new CreateReservationRequest(inward.LotId, a.Chamber2.Id, 5)));
        var invoice = Assert.Single((await Read<BillingRunResult>(await a.Client.PostAsJsonAsync("/api/billing/runs", new RunBillingRequest(2026, 11)))).Invoices);
        var payment = await Read<PaymentDto>(await a.Client.PostAsJsonAsync("/api/payments", new RecordPaymentRequest(a.Customer.Id, 100m)));
        var advance = await Read<AdvanceDto>(await a.Client.PostAsJsonAsync("/api/advances", new RecordAdvanceRequest(a.Customer.Id, 100m)));

        var b = await api.CreateWorldAsync();
        string[] reads =
        [
            $"/api/facilities/{a.Facility.Id}", $"/api/customers/{a.Customer.Id}", $"/api/inward-passes/{inward.Id}",
            $"/api/outward-passes/{outward.Id}", $"/api/lots/{inward.LotId}", $"/api/reservations/{hold.Id}", $"/api/invoices/{invoice.Id}",
            $"/api/payments/{payment.Id}", $"/api/advances/{advance.Id}", $"/api/customers/{a.Customer.Id}/statement",
            $"/api/customers/{a.Customer.Id}/dues", $"/api/facilities/{a.Facility.Id}/inventory",
        ];
        foreach (var url in reads)
            Assert.True((await b.Client.GetAsync(url)).StatusCode == HttpStatusCode.NotFound, $"GET {url} should be 404");

        var cancel = new CancelPassRequest("Trying someone else's pass");
        var voidReq = new VoidRequest("Trying someone else's money");
        (string Url, object Body)[] writes =
        [
            ($"/api/outward-passes/{outward.Id}/cancel", cancel), ($"/api/inward-passes/{inward.Id}/cancel", cancel),
            ($"/api/invoices/{invoice.Id}/void", voidReq), ($"/api/payments/{payment.Id}/void", voidReq), ($"/api/advances/{advance.Id}/void", voidReq),
            ($"/api/reservations/{hold.Id}/release", new { }),
        ];
        foreach (var (url, body) in writes)
            Assert.True((await b.Client.PostAsJsonAsync(url, body)).StatusCode == HttpStatusCode.NotFound, $"POST {url} should be 404");

        // Nothing of A's leaks into B's lists or reports.
        var dash = await b.Client.GetFromJsonAsync<DashboardDto>("/api/dashboard", Json.Options);
        Assert.Equal(0, dash!.BagsInStore);
        Assert.Equal(0, (await b.Client.GetFromJsonAsync<PagedResult<MovementRowDto>>("/api/reports/movements", Json.Options))!.Total);
        Assert.Equal(0, (await b.Client.GetFromJsonAsync<PagedResult<InvoiceSummaryDto>>("/api/invoices", Json.Options))!.Total);
        // And A's data is intact.
        Assert.Equal(90, (await a.LotAsync(inward.LotId)).BagsOnHand);
    }

    [Fact]
    public async Task Forged_tampered_or_expired_tokens_are_rejected()
    {
        var w = await api.CreateWorldAsync();
        var other = await api.CreateWorldAsync();
        var token = w.Auth.AccessToken;
        var parts = token.Split('.');
        var payload = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(B64Decode(parts[1]))!;

        // 1. Same signature, payload switched to another tenant.
        var switched = new Dictionary<string, object?>(payload.ToDictionary(k => k.Key, k => (object?)k.Value)) { ["tenant_id"] = other.Auth.User.TenantId };
        var tampered = $"{parts[0]}.{B64(JsonSerializer.Serialize(switched))}.{parts[2]}";
        // 2. Unsigned "alg": "none".
        var none = $"{B64("""{"alg":"none","typ":"JWT"}""")}.{parts[1]}.";
        // 3. Correct algorithm but a guessed key.
        var guessed = Sign(parts[0], parts[1], "not-the-real-signing-key-0123456789abcdef");
        // 4. Real key, expired.
        var expiredPayload = new Dictionary<string, object?>(payload.ToDictionary(k => k.Key, k => (object?)k.Value))
        {
            ["exp"] = DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds(),
            ["nbf"] = DateTimeOffset.UtcNow.AddHours(-2).ToUnixTimeSeconds(),
            ["iat"] = DateTimeOffset.UtcNow.AddHours(-2).ToUnixTimeSeconds(),
        };
        var expired = Sign(parts[0], B64(JsonSerializer.Serialize(expiredPayload)), ApiFactory.SigningKey);

        foreach (var (name, jwt) in new[] { ("tampered", tampered), ("none", none), ("guessed key", guessed), ("expired", expired) })
        {
            var client = api.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
            Assert.True((await client.GetAsync("/api/customers")).StatusCode == HttpStatusCode.Unauthorized, $"{name} token was accepted");
        }

        // Control: the genuine token still works, and re-signing an unchanged payload with the real key works too.
        var genuine = api.CreateClient();
        genuine.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Sign(parts[0], parts[1], ApiFactory.SigningKey));
        Assert.Equal(HttpStatusCode.OK, (await genuine.GetAsync("/api/customers")).StatusCode);
    }

    [Fact]
    public async Task Search_input_is_never_executed_as_sql()
    {
        var w = await api.CreateWorldAsync();
        await api.CreateWorldAsync(); // another tenant with its own customer
        foreach (var attack in new[] { "' OR 1=1 --", "%' OR tenant_id IS NOT NULL --", "'; DROP TABLE customers; --", "\\", "%_%" })
        {
            var res = await w.Client.GetAsync($"/api/customers?search={Uri.EscapeDataString(attack)}");
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            var page = await res.Content.ReadFromJsonAsync<PagedResult<CustomerDto>>(Json.Options);
            Assert.All(page!.Items, c => Assert.Equal(w.Customer.Id, c.Id)); // at most our own customer, never another tenant's
        }
        Assert.Equal(HttpStatusCode.OK, (await w.Client.GetAsync("/api/customers")).StatusCode); // table still there
    }

    [Fact]
    public async Task Responses_carry_security_headers_and_no_server_banner()
    {
        var w = await api.CreateWorldAsync();
        var res = await w.Client.GetAsync("/api/customers");
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("frame-ancestors 'none'", res.Headers.GetValues("Content-Security-Policy").Single());
        Assert.True(res.Headers.CacheControl?.NoStore);
        Assert.False(res.Headers.Contains("Server"));
    }

    [Fact]
    public async Task Csv_exports_neutralise_spreadsheet_formulas_in_names()
    {
        var w = await api.CreateWorldAsync();
        var evil = await Read<CustomerDto>(await w.Client.PostAsJsonAsync("/api/customers", new SaveCustomerRequest("=HYPERLINK(\"http://x\",\"Pay\")")));
        await w.PostInwardAsync(new CreateInwardPassRequest(w.Facility.Id, evil.Id, w.Commodity.Id, [new InwardLineRequest(w.Chamber2.Id, 5)]));

        var csv = await w.Client.GetStringAsync("/api/reports/stock.csv");
        Assert.Contains("\"'=HYPERLINK(\"\"http://x\"\",\"\"Pay\"\")\"", csv);
        Assert.DoesNotContain(",=HYPERLINK", csv);
    }

    [Fact]
    public async Task Sign_up_can_be_closed_on_a_pilot_server()
    {
        using var closed = api.WithWebHostBuilder(b => b.UseSetting("Registration:Enabled", "false"));
        var res = await closed.CreateClient().PostAsJsonAsync("/api/auth/register",
            new RegisterTenantRequest("Closed Cold Store", "closed-cs", $"owner-{Guid.NewGuid():N}@closed.pk", "Passw0rd!x", null, null));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Contains("registration_closed", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Repeated_wrong_passwords_lock_the_account()
    {
        var (_, auth) = await api.RegisterTenantAsync();
        var client = api.CreateClient();
        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.Email, "wrong-password-1"));
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(auth.User.Email, "Passw0rd!x")); // even the right one
        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
        Assert.Contains("locked_out", await res.Content.ReadAsStringAsync());
    }

    private static string B64(string s) => B64(Encoding.UTF8.GetBytes(s));
    private static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static string B64Decode(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Encoding.UTF8.GetString(Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=')));
    }

    private static string Sign(string header, string payload, string key)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        return $"{header}.{payload}.{B64(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{header}.{payload}")))}";
    }
}
