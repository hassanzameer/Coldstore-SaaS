using ColdStore.Infrastructure.Tenancy;

namespace ColdStore.UnitTests.Infrastructure;

public class TenantContextTests
{
    [Fact]
    public async Task RunAsSystem_restores_tenant_scope_afterwards()
    {
        var ctx = new TenantContext();
        var tenantId = Guid.NewGuid();
        ctx.SetTenant(tenantId, null);

        var inside = await ctx.RunAsSystemAsync(() => Task.FromResult(ctx.BypassTenantIsolation));

        Assert.True(inside);
        Assert.False(ctx.BypassTenantIsolation);
        Assert.Equal(tenantId, ctx.TenantId);
    }

    [Fact]
    public async Task RunAsSystem_restores_scope_even_when_action_throws()
    {
        var ctx = new TenantContext();
        ctx.SetTenant(Guid.NewGuid(), null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => ctx.RunAsSystemAsync<int>(() => throw new InvalidOperationException()));
        Assert.False(ctx.BypassTenantIsolation);
    }
}
