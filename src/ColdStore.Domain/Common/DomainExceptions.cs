namespace ColdStore.Domain.Common;

/// <summary>A business rule was violated. Mapped to HTTP 422 with <see cref="Code"/> in the problem details.</summary>
public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class NotFoundException(string entity, object id)
    : DomainException("not_found", $"{entity} '{id}' was not found.");

public sealed class ConflictException(string code, string message) : DomainException(code, message);

public enum PlanLimit
{
    Facilities,
    Chambers,
    Users,
}

/// <summary>The tenant's subscription plan does not allow this. Mapped to HTTP 403 with code "plan_limit_reached".</summary>
public sealed class PlanLimitExceededException(PlanLimit limit, int max)
    : DomainException("plan_limit_reached", $"Your plan allows at most {max} {limit.ToString().ToLowerInvariant()}. Upgrade to add more.")
{
    public PlanLimit Limit { get; } = limit;
    public int Max { get; } = max;
}

/// <summary>The user's role does not allow this action. Mapped to HTTP 403.</summary>
public sealed class ForbiddenDomainException(string code, string message) : DomainException(code, message);
