using ColdStore.Infrastructure.Identity;

namespace ColdStore.Infrastructure.Services;

/// <summary>Issues access tokens. Implemented in the API project, which owns JWT configuration.</summary>
public interface ITokenService
{
    TokenResult Create(ApplicationUser user, IReadOnlyList<string> roles);
}
