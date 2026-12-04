using System.Net;
using System.Net.Http.Json;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Seeding;
using ColdStore.Infrastructure.Services;
using ColdStore.Infrastructure.Tenancy;
using ColdStore.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ColdStore.IntegrationTests;

/// <summary>A second tenant must never see or touch the demo tenant's data, through the API or the database.</summary>
public class TenantIsolationTests(ApiFactory api) : IClassFixture<ApiFactory>
{
    private async Task<FacilityDto> DemoFacilityAsync()
    {
        var demo = await api.LoginAsync(DataSeeder.DemoOwnerEmail);
        return (await demo.GetFromJsonAsync<List<FacilityDto>>("/api/facilities", Json.Options))!.First();
    }

    [Fact]
    public async Task Other_tenant_cannot_list_read_update_or_extend_foreign_facilities()
    {
        var demoFacility = await DemoFacilityAsync();
        var (other, _) = await api.RegisterTenantAsync("Intruder Cold Store");

        Assert.Empty((await other.GetFromJsonAsync<List<FacilityDto>>("/api/facilities", Json.Options))!);
        Assert.Empty((await other.GetFromJsonAsync<List<CommodityDto>>("/api/commodities", Json.Options))!);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/facilities/{demoFacility.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/facilities/{demoFacility.Id}/chambers")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PutAsJsonAsync($"/api/facilities/{demoFacility.Id}", new SaveFacilityRequest("Hijacked", "HJK"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PostAsJsonAsync($"/api/facilities/{demoFacility.Id}/chambers", new SaveChamberRequest("Sneaky", "S1"))).StatusCode);

        var users = await other.GetFromJsonAsync<List<UserDto>>("/api/users", Json.Options);
        Assert.Single(users!); // only its own owner
    }

    [Fact]
    public async Task Other_tenant_cannot_see_customers_lots_or_passes_or_post_into_foreign_facilities()
    {
        var demo = await api.LoginAsync(DataSeeder.DemoOwnerEmail);
        var demoLot = (await demo.GetFromJsonAsync<PagedResult<LotDto>>("/api/lots", Json.Options))!.Items.First();
        var demoCustomer = (await demo.GetFromJsonAsync<PagedResult<CustomerDto>>("/api/customers", Json.Options))!.Items.First();
        var demoFacility = (await demo.GetFromJsonAsync<List<FacilityDto>>("/api/facilities", Json.Options))!.First();
        var w = await api.CreateWorldAsync();

        Assert.Equal(0, (await w.Client.GetFromJsonAsync<PagedResult<LotDto>>("/api/lots", Json.Options))!.Total);
        Assert.Equal(1, (await w.Client.GetFromJsonAsync<PagedResult<CustomerDto>>("/api/customers", Json.Options))!.Total);
        Assert.Equal(0, (await w.Client.GetFromJsonAsync<PagedResult<InwardPassDto>>("/api/inward-passes", Json.Options))!.Total);
        Assert.Equal(HttpStatusCode.NotFound, (await w.Client.GetAsync($"/api/lots/{demoLot.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await w.Client.GetAsync($"/api/customers/{demoCustomer.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await w.Client.GetAsync($"/api/facilities/{demoFacility.Id}/inventory")).StatusCode);
        Assert.DoesNotContain((await w.Client.GetFromJsonAsync<List<OccupancyFacility>>("/api/occupancy", Json.Options))!, f => f.FacilityId == demoFacility.Id);

        // Own customer + foreign facility, and foreign customer + own facility, are both refused.
        Assert.Equal(HttpStatusCode.NotFound, (await w.PostInwardAsync(w.Inward((w.Chamber1, 1)) with { FacilityId = demoFacility.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await w.PostInwardAsync(w.Inward((w.Chamber1, 1)) with { CustomerId = demoCustomer.Id })).StatusCode);
    }

    [Fact]
    public async Task Stock_ledger_is_append_only_in_the_database()
    {
        await using var conn = new Npgsql.NpgsqlConnection(api.AppConnectionString);
        await conn.OpenAsync();
        await using var cmd = new Npgsql.NpgsqlCommand("""
            SELECT set_config('app.bypass_rls', 'on', false);
            UPDATE stock_movements SET bags = bags + 1;
            """, conn);
        var ex = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => cmd.ExecuteNonQueryAsync());
        Assert.Contains("append-only", ex.MessageText);
    }

    [Fact]
    public async Task Row_level_security_blocks_cross_tenant_reads_even_without_ef_filters()
    {
        var (_, auth) = await api.RegisterTenantAsync("RLS Probe");
        using var scope = api.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().SetTenant(auth.User.TenantId!.Value, null);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // IgnoreQueryFilters removes the application-level guard; only Postgres RLS remains.
        Assert.Equal(0, await db.Facilities.IgnoreQueryFilters().CountAsync());
        Assert.Equal(0, await db.Chambers.IgnoreQueryFilters().CountAsync());
        Assert.Equal(0, await db.Commodities.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task Row_level_security_blocks_writes_into_another_tenant()
    {
        var demoFacility = await DemoFacilityAsync();
        var (_, auth) = await api.RegisterTenantAsync("RLS Writer");
        await using var conn = new Npgsql.NpgsqlConnection(api.AppConnectionString);
        await conn.OpenAsync();
        await using (var set = new Npgsql.NpgsqlCommand($"SELECT set_config('app.tenant_id', '{auth.User.TenantId}', false)", conn))
            await set.ExecuteNonQueryAsync();

        // Copying the demo facility's row into a new chamber finds nothing to copy: RLS hides it.
        await using var copy = new Npgsql.NpgsqlCommand($"""
            INSERT INTO chambers (id, tenant_id, facility_id, name, code, capacity_bags, capacity_kg, is_active, created_at)
            SELECT gen_random_uuid(), tenant_id, id, 'evil', 'EVIL', 0, 0, true, now() FROM facilities WHERE id = '{demoFacility.Id}';
            """, conn);
        Assert.Equal(0, await copy.ExecuteNonQueryAsync());

        // Writing a row stamped with the other tenant's id is rejected outright.
        await using var direct = conn.CreateCommand();
        direct.CommandText = $"""
            INSERT INTO chambers (id, tenant_id, facility_id, name, code, capacity_bags, capacity_kg, is_active, created_at)
            VALUES (gen_random_uuid(), '{(await DemoTenantIdAsync())}', '{demoFacility.Id}', 'evil', 'EVIL2', 0, 0, true, now());
            """;
        var ex = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => direct.ExecuteNonQueryAsync());
        Assert.Equal("42501", ex.SqlState); // insufficient_privilege: new row violates row-level security policy
    }

    private async Task<Guid> DemoTenantIdAsync()
    {
        var demo = await api.LoginAsync(DataSeeder.DemoOwnerEmail);
        return (await demo.GetFromJsonAsync<CurrentUserDto>("/api/auth/me", Json.Options))!.TenantId!.Value;
    }
}
