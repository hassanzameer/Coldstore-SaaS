using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ColdStore.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the real API against a throw-away Postgres database owned by a NON-superuser role, so row-level security
/// is actually enforced (superusers bypass RLS). Needs a reachable Postgres; set TEST_PG_ADMIN to override.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AppRole = "coldstore_app";
    public const string AppPassword = "coldstore_app";
    public const string DemoPassword = "Demo@12345";

    private static readonly string AdminCs =
        Environment.GetEnvironmentVariable("TEST_PG_ADMIN") ?? "Host=localhost;Username=postgres;Password=postgres;Database=postgres";

    private readonly string _dbName = $"coldstore_test_{Guid.NewGuid():N}";
    public string AppConnectionString { get; private set; } = "";

    public async Task InitializeAsync()
    {
        await using var conn = new NpgsqlConnection(AdminCs);
        await conn.OpenAsync();
        await Exec(conn, $"""
            DO $$ BEGIN
              CREATE ROLE {AppRole} LOGIN PASSWORD '{AppPassword}' NOSUPERUSER NOBYPASSRLS;
            EXCEPTION
              -- Test classes start in parallel; on a fresh server several may race to create the role.
              WHEN duplicate_object OR unique_violation THEN NULL;
            END $$;
            """);
        await Exec(conn, $"CREATE DATABASE {_dbName} OWNER {AppRole}");
        AppConnectionString = new NpgsqlConnectionStringBuilder(AdminCs)
        {
            Database = _dbName, Username = AppRole, Password = AppPassword,
        }.ConnectionString;
        _ = Server; // start the host now: runs migrations + seed once per fixture
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", AppConnectionString);
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdef");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Seed:DemoData", "true");
        builder.UseSetting("Seed:DemoPassword", DemoPassword);
        builder.UseSetting("RateLimits:AuthPerMinute", "10000");
        // Billing arrives in Milestone 4; until then tests set what a customer owes directly.
        builder.ConfigureTestServices(s => s.AddSingleton<IDuesService>(new FakeDues(Dues)));
    }

    /// <summary>Outstanding dues (Rs) per customer id, read by the API's dues check.</summary>
    public ConcurrentDictionary<Guid, decimal> Dues { get; } = new();

    private sealed class FakeDues(ConcurrentDictionary<Guid, decimal> dues) : IDuesService
    {
        public Task<decimal> OutstandingAsync(Guid customerId, CancellationToken ct = default) => Task.FromResult(dues.GetValueOrDefault(customerId));
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var conn = new NpgsqlConnection(AdminCs);
        await conn.OpenAsync();
        await Exec(conn, $"DROP DATABASE IF EXISTS {_dbName} WITH (FORCE)");
    }

    public async Task<HttpClient> LoginAsync(string email, string password = DemoPassword)
    {
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        res.EnsureSuccessStatusCode();
        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>(Json.Options))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    /// <summary>Signs up a brand-new tenant (Starter plan) and returns a client logged in as its owner.</summary>
    public async Task<(HttpClient Client, AuthResponse Auth)> RegisterTenantAsync(string? name = null)
    {
        var client = CreateClient();
        var email = $"owner-{Guid.NewGuid():N}@example.pk";
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterTenantRequest(name ?? "Test Cold Store", "Test Owner", email, "Passw0rd!x", null, "Lahore"));
        res.EnsureSuccessStatusCode();
        var auth = (await res.Content.ReadFromJsonAsync<AuthResponse>(Json.Options))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return (client, auth);
    }

    private static async Task Exec(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }
}

public static class Json
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };
}
