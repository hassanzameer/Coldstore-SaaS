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
}

public class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole() => Id = Guid.CreateVersion7();
    public ApplicationRole(string name) : this() { Name = name; NormalizedName = name.ToUpperInvariant(); }
}
