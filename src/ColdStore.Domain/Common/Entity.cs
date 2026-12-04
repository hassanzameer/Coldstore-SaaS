namespace ColdStore.Domain.Common;

/// <summary>Base type for every persisted entity. IDs are UUIDv7 (time-ordered, index friendly, safe to generate offline on mobile).</summary>
public abstract class Entity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

/// <summary>Marks data that belongs to exactly one tenant. Enforced by EF global query filters and Postgres RLS.</summary>
public interface ITenantOwned
{
    Guid TenantId { get; set; }
}

public abstract class TenantEntity : Entity, ITenantOwned
{
    public Guid TenantId { get; set; }
}
