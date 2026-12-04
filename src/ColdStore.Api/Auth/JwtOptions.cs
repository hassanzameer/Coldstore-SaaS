namespace ColdStore.Api.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "coldstore";
    public string Audience { get; set; } = "coldstore-clients";
    /// <summary>HMAC-SHA256 key, at least 32 bytes. Must come from a secret store outside Development.</summary>
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 480;
}

public static class AppClaims
{
    public const string TenantId = "tenant_id";
    public const string Role = "role";
    public const string TenantPolicy = "TenantUser";
}
