namespace ColdStore.Api.Infrastructure;

/// <summary>Defensive headers on every API response. The API serves JSON only, so the policy forbids everything else.</summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext http)
    {
        http.Response.OnStarting(() =>
        {
            var h = http.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            h["Referrer-Policy"] = "no-referrer";
            h["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
            h["Cross-Origin-Resource-Policy"] = "same-origin";
            // Responses carry customer and money data: never cache them on shared machines.
            if (http.Request.Path.StartsWithSegments("/api")) h.CacheControl = "no-store";
            h.Remove("Server");
            return Task.CompletedTask;
        });
        return next(http);
    }
}
