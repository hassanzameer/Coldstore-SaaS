using System.Text;
using System.Threading.RateLimiting;
using ColdStore.Api.Auth;
using ColdStore.Api.Infrastructure;
using ColdStore.Infrastructure;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Seeding;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddInfrastructure(config);

// ---- Auth: JWT bearer with tenant claim ----
builder.Services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));
var jwt = config.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes. Set it via environment variable Jwt__SigningKey.");

builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
        NameClaimType = "name",
        RoleClaimType = AppClaims.Role,
        ClockSkew = TimeSpan.FromMinutes(1),
        // Only the algorithm we sign with: rejects "none" and algorithm-confusion tokens.
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        RequireExpirationTime = true,
        RequireSignedTokens = true,
    };
});
builder.Services.AddAuthorization(o =>
{
    // Secure by default: any endpoint without its own [Authorize]/[AllowAnonymous] needs a tenant user.
    var tenantUser = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim(AppClaims.TenantId).Build();
    o.AddPolicy(AppClaims.TenantPolicy, tenantUser);
    o.FallbackPolicy = tenantUser;
});

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = config.GetValue("RateLimits:AuthPerMinute", 20), Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();
// Behind the production reverse proxy (Caddy/nginx) the client IP arrives in X-Forwarded-For; the rate limiter
// needs it. Only enable when the API is not reachable directly, or the header could be spoofed.
if (config.GetValue("ReverseProxy:Enabled", false))
    builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
        o.ForwardLimit = 2;
    });
builder.WebHost.ConfigureKestrel(k => k.AddServerHeader = false);
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(config.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"])
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

await InitialiseDatabaseAsync(app);

if (config.GetValue("ReverseProxy:Enabled", false)) app.UseForwardedHeaders();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseCors();
app.UseAuthentication();
app.UseMiddleware<TenantContextMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

app.Run();

static async Task InitialiseDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var sp = scope.ServiceProvider;
    var config = sp.GetRequiredService<IConfiguration>();
    sp.GetRequiredService<ColdStore.Infrastructure.Tenancy.TenantContext>().SetSystem();
    if (config.GetValue("Database:MigrateOnStartup", false))
        await sp.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    var seed = config.GetSection(SeedOptions.Section).Get<SeedOptions>() ?? new SeedOptions();
    if (config.GetValue("Database:SeedOnStartup", true))
        await sp.GetRequiredService<DataSeeder>().SeedAsync(seed);
}

public partial class Program;
