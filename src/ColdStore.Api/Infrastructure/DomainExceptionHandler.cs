using ColdStore.Domain.Common;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Infrastructure;

/// <summary>Maps domain exceptions to RFC 7807 problem details with a stable machine-readable "code".</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problems, ILogger<DomainExceptionHandler> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        var (status, code, title) = ex switch
        {
            InvalidCredentialsException e => (StatusCodes.Status401Unauthorized, e.Code, e.Message),
            NotFoundException e => (StatusCodes.Status404NotFound, e.Code, e.Message),
            ConflictException e => (StatusCodes.Status409Conflict, e.Code, e.Message),
            PlanLimitExceededException e => (StatusCodes.Status403Forbidden, e.Code, e.Message),
            ForbiddenDomainException e => (StatusCodes.Status403Forbidden, e.Code, e.Message),
            DomainException { Code: "tenant_suspended" or "forbidden_role" } e => (StatusCodes.Status403Forbidden, e.Code, e.Message),
            DomainException { Code: "locked_out" } e => (StatusCodes.Status429TooManyRequests, e.Code, e.Message),
            DomainException e => (StatusCodes.Status422UnprocessableEntity, e.Code, e.Message),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "forbidden", "Access denied."),
            _ => (0, "", ""),
        };
        if (status == 0) return false;

        log.LogInformation("Request failed with {Code}: {Message}", code, ex.Message);
        http.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = ex,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Extensions = { ["code"] = code } },
        });
    }
}
