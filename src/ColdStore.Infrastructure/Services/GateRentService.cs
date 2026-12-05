using ColdStore.Domain.Billing;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

/// <summary>
/// What must be paid before bags leave (decision D1, confirmed 2026-12-05).
/// </summary>
/// <param name="Balance">Ledger balance; negative when the customer has paid in advance.</param>
/// <param name="EarlierSeasonRent">Season rent on bags that already left but is not yet invoiced.</param>
/// <param name="SeasonRentOnTheseBags">Season rent on the bags in this request.</param>
/// <param name="ToCollect">Balance + both rents, never below zero. Above zero blocks the pass unless an Owner/Admin overrides.</param>
public sealed record GateRentQuote(decimal Balance, decimal EarlierSeasonRent, decimal SeasonRentOnTheseBags, decimal ToCollect);

/// <param name="SellerPaidSale">The bags are being sold inside the store with the seller paying the season rent.</param>
public sealed record GateRentQuoteRequest(Guid CustomerId, IReadOnlyList<OutwardLineRequest> Lines, bool SellerPaidSale = false);

public interface IGateRentService
{
    /// <summary>
    /// Works out what the customer must have paid before <paramref name="lines"/> leave on <paramref name="at"/>.
    /// With <paramref name="sellerPaidSale"/> the bags are being sold inside the store with the seller paying the rent.
    /// </summary>
    Task<GateRentQuote> QuoteAsync(Guid customerId, IReadOnlyCollection<LotWithdrawal> lines, DateTimeOffset at, bool sellerPaidSale,
        CancellationToken ct = default);
}

internal sealed class GateRentService(AppDbContext db, IAccountsService accounts, ITenantContext tenant, TimeProvider clock) : IGateRentService
{
    private static readonly DateOnly Beginning = new(2000, 1, 1);

    public async Task<GateRentQuote> QuoteAsync(Guid customerId, IReadOnlyCollection<LotWithdrawal> lines, DateTimeOffset at,
        bool sellerPaidSale, CancellationToken ct = default)
    {
        var t = await db.Tenants.Where(x => x.Id == tenant.TenantId).Select(x => new { x.TimeZone, x.SeasonalRentDue }).SingleAsync(ct);
        var zone = BillingService.Zone(t.TimeZone);
        var on = BillingService.LocalDate(at, zone);
        var today = BillingService.LocalDate(clock.GetUtcNow(), zone);
        var end = on > today ? on : today;

        // The bags being checked are billed as if their document were already posted, under a marker id.
        var pending = Guid.NewGuid();
        var type = sellerPaidSale ? StockMovementType.TransferOut : StockMovementType.Outward;
        var extra = lines.Select(l => new BillableMovement(l.LotId, l.ChamberId, type, -l.Bags, on, pending, "pending")).ToList();

        // Whole history up to today, as one period; Today = End keeps time-based (monthly/daily) charges out of it.
        var input = await BillingService.LoadInputAsync(db, t.SeasonalRentDue, new BillingPeriod(Beginning, end), end, zone,
            customerId, extra, sellerPaidSale ? new HashSet<Guid> { pending } : null, ct);
        var due = GateRent.From(BillingCalculator.Calculate(input), pending);

        var balance = await accounts.BalanceAsync(customerId, ct);
        return new GateRentQuote(balance, due.EarlierUnbilled, due.OnThese, Math.Max(balance + due.Total, 0));
    }
}
