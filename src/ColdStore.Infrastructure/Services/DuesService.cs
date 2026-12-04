namespace ColdStore.Infrastructure.Services;

/// <summary>
/// How much a customer owes (rent, advances, charges) right now. Unpaid dues block outward gate passes unless an
/// Owner/Admin overrides. Implemented by <see cref="LedgerDuesService"/> (the customer ledger balance).
/// </summary>
public interface IDuesService
{
    Task<decimal> OutstandingAsync(Guid customerId, CancellationToken ct = default);
}
