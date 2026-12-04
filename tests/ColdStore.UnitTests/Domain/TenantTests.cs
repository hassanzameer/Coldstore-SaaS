using ColdStore.Domain.Tenants;

namespace ColdStore.UnitTests.Domain;

public class TenantTests
{
    [Theory]
    [InlineData(TenantStatus.Trial, true)]
    [InlineData(TenantStatus.Active, true)]
    [InlineData(TenantStatus.PastDue, true)]
    [InlineData(TenantStatus.Suspended, false)]
    [InlineData(TenantStatus.Cancelled, false)]
    public void Only_live_tenants_can_operate(TenantStatus status, bool expected) =>
        Assert.Equal(expected, new Tenant { Name = "T", Slug = "t", Status = status }.CanOperate);

    [Fact]
    public void Entity_ids_are_time_ordered_uuid_v7()
    {
        var a = new Tenant { Name = "A", Slug = "a" };
        Assert.Equal(7, a.Id.Version);
    }
}
