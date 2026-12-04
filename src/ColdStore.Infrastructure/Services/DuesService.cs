namespace ColdStore.Infrastructure.Services;

/// <summary>
/// How much a customer owes (rent, advances, charges) right now. Unpaid dues block outward gate passes unless an
/// Owner/Admin overrides. Milestone 4 replaces <see cref="NoDuesService"/> with the customer ledger.
/// </summary>
public interface IDuesService
{
    Task<decimal> OutstandingAsync(Guid customerId, CancellationToken ct = default);
}

/// <summary>Until billing exists (Milestone 4) nobody owes anything, so nothing is blocked.</summary>
internal sealed class NoDuesService : IDuesService
{
    public Task<decimal> OutstandingAsync(Guid customerId, CancellationToken ct = default) => Task.FromResult(0m);
}
