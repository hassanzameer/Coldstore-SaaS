using ColdStore.Domain.Identity;
using Microsoft.AspNetCore.Identity;

namespace ColdStore.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser() => Id = Guid.CreateVersion7();

    /// <summary>Owning tenant. Null only for platform super admins.</summary>
    public Guid? TenantId { get; set; }
    public required string FullName { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }

    /// <summary>Portal admins only: has every right and manages the other portal admins.</summary>
    public bool IsMasterAdmin { get; set; }
    /// <summary>Portal admins only: what a non-master admin may change.</summary>
    public PlatformRights PlatformRights { get; set; }
    /// <summary>Set when a portal admin is deleted. The row stays so history still names who did what.</summary>
    public DateTimeOffset? DeletedAt { get; set; }
}

public class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole() => Id = Guid.CreateVersion7();
    public ApplicationRole(string name) : this() { Name = name; NormalizedName = name.ToUpperInvariant(); }
}
