using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;
using ColdStore.Domain.Inventory;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

// ---- Contracts ----
public sealed record CreateOwnershipTransferRequest(
    Guid FacilityId,
    Guid FromCustomerId,
    Guid ToCustomerId,
    [Required, MinLength(1), MaxLength(StockOperationRules.MaxTransferLines)] IReadOnlyList<OutwardLineRequest> Lines,
    TransferRentPayer RentPaidBy = TransferRentPayer.Buyer,
    DateTimeOffset? TransferredAt = null,
    [Range(0, 10_000_000_000)] decimal? AgreedPrice = null,
    [StringLength(500)] string? Remarks = null,
    bool OverrideDues = false,
    [StringLength(500)] string? OverrideReason = null,
    // The store itself buys the bags for cash (A47). ToCustomerId is ignored; AgreedPrice is required; the seller pays the season rent.
    bool StoreBuys = false);

public sealed record OwnershipTransferLineDto(Guid FromLotId, string FromLotNumber, Guid ToLotId, string ToLotNumber, Guid ChamberId,
    string ChamberCode, int Bags);

public sealed record OwnershipTransferDto(Guid Id, string Number, DateTimeOffset TransferredAt, Guid FacilityId, string FacilityName,
    Guid FromCustomerId, string FromCustomerName, string FromCustomerCode, Guid ToCustomerId, string ToCustomerName, string ToCustomerCode,
    TransferRentPayer RentPaidBy, decimal? AgreedPrice, string? Remarks, bool DuesOverridden, decimal DuesAtIssue, string? DuesOverrideReason,
    GatePassStatus Status, DateTimeOffset? CancelledAt, string? CancelReason, int TotalBags, IReadOnlyList<OwnershipTransferLineDto> Lines,
    decimal SeasonRentAtIssue = 0, bool IsStorePurchase = false, decimal CashPaidOut = 0);

public sealed record StockOperationQuery : PageQuery
{
    public Guid? FacilityId { get; init; }
    public Guid? CustomerId { get; init; }
    public Guid? LotId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}

public sealed record CreateChamberMoveRequest(
    Guid LotId,
    Guid FromChamberId,
    Guid ToChamberId,
    [Range(1, InwardPosting.MaxBagsPerLine)] int Bags,
    DateTimeOffset? MovedAt = null,
    [StringLength(500)] string? Remarks = null);

public sealed record ChamberMoveDto(Guid Id, string Number, DateTimeOffset MovedAt, Guid LotId, string LotNumber, Guid CustomerId, string CustomerName,
    Guid FromChamberId, string FromChamberCode, Guid ToChamberId, string ToChamberCode, int Bags, string? Remarks);

public sealed record CreateStockCountRequest(
    Guid LotId,
    Guid ChamberId,
    [Range(0, InwardPosting.MaxBagsPerLine)] int CountedBags,
    [Required, StringLength(500, MinimumLength = 5)] string Reason);

public sealed record StockCountDto(Guid Id, string Number, DateTimeOffset CountedAt, Guid LotId, string LotNumber, Guid CustomerId, string CustomerName,
    Guid ChamberId, string ChamberCode, int BookBags, int CountedBags, int Difference, string Reason, string? CountedBy);

public interface IStockOperationsService
{
    /// <summary>
    /// Sells bags to another customer without moving them (A10). Under lot locks: checks the seller's stock and
    /// reservations, the seller's dues (same rule and override as an outward pass), then writes TransferOut on the
    /// seller's lots and TransferIn on a new lot per line for the buyer, all in one transaction.
    /// </summary>
    Task<(OwnershipTransferDto Transfer, bool Created)> CreateTransferAsync(CreateOwnershipTransferRequest request, string? clientRequestId,
        bool userMayOverrideDues, CancellationToken ct = default);
    /// <summary>Undoes a transfer while all of the buyer's bags are untouched. Audited.</summary>
    Task<OwnershipTransferDto> CancelTransferAsync(Guid id, string reason, CancellationToken ct = default);
    Task<OwnershipTransferDto> TransferAsync(Guid id, CancellationToken ct = default);
    Task<PagedResult<OwnershipTransferDto>> TransfersAsync(StockOperationQuery query, CancellationToken ct = default);

    /// <summary>Moves bags of a lot to another chamber of the same facility, checking the destination's free space.</summary>
    Task<(ChamberMoveDto Move, bool Created)> MoveAsync(CreateChamberMoveRequest request, string? clientRequestId, CancellationToken ct = default);
    Task<PagedResult<ChamberMoveDto>> MovesAsync(StockOperationQuery query, CancellationToken ct = default);

    /// <summary>Records a physical count that differs from the books and posts the difference as an adjustment. Audited.</summary>
    Task<StockCountDto> CountAsync(CreateStockCountRequest request, CancellationToken ct = default);
    Task<PagedResult<StockCountDto>> CountsAsync(StockOperationQuery query, CancellationToken ct = default);
}

internal sealed class StockOperationsService(
    AppDbContext db,
    IStockService stock,
    IGateRentService gateRent,
    IDocumentNumberer numbers,
    ITenantContext tenant,
    TimeProvider clock) : IStockOperationsService
{
    private static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(10);

    // ---------- Ownership transfers ----------

    public async Task<(OwnershipTransferDto Transfer, bool Created)> CreateTransferAsync(CreateOwnershipTransferRequest r, string? clientRequestId,
        bool userMayOverrideDues, CancellationToken ct = default)
    {
        clientRequestId = MoneyHelpers.Key(clientRequestId);
        if (clientRequestId is not null && await db.OwnershipTransfers.Where(x => x.ClientRequestId == clientRequestId).Select(x => x.Id).FirstOrDefaultAsync(ct) is var found && found != Guid.Empty)
            return (await TransferAsync(found, ct), false);
        if (r.StoreBuys)
        {
            if (r.AgreedPrice is not > 0) throw new DomainException("price_required", "Enter the price the store pays for these bags.");
            // The store does not bill itself, so the season rent on bags it buys is the seller's, settled out of the price.
            r = r with { ToCustomerId = await StoreAccountIdAsync(ct), RentPaidBy = TransferRentPayer.Seller, OverrideDues = false, OverrideReason = null };
        }
        StockOperationRules.ValidateTransferParties(r.FromCustomerId, r.ToCustomerId);
        if (!Enum.IsDefined(r.RentPaidBy)) throw new DomainException("invalid_rent_payer", "Say whether the buyer or the seller pays the season rent.");
        if (r.AgreedPrice is { } price && Money.Round(price) != price) throw new DomainException("invalid_amount", "Price can have at most 2 decimal places.");

        var now = clock.GetUtcNow();
        var at = (r.TransferredAt ?? now).ToUniversalTime();
        if (at > now + FutureTolerance) throw new DomainException("invalid_date", "Transfer time cannot be in the future.");
        var facility = await db.Facilities.SingleOrDefaultAsync(f => f.Id == r.FacilityId, ct) ?? throw new NotFoundException("Facility", r.FacilityId);
        var seller = await db.Customers.SingleOrDefaultAsync(c => c.Id == r.FromCustomerId, ct) ?? throw new NotFoundException("Customer", r.FromCustomerId);
        var buyer = await db.Customers.SingleOrDefaultAsync(c => c.Id == r.ToCustomerId, ct) ?? throw new NotFoundException("Customer", r.ToCustomerId);
        if (!buyer.IsActive) throw new DomainException("customer_inactive", $"Customer {buyer.Code} is inactive.");
        var tenantDue = await db.Tenants.Where(t => t.Id == tenant.TenantId).Select(t => t.SeasonalRentDue).SingleAsync(ct);

        var requested = r.Lines.Select(l => new LotWithdrawal(l.LotId, l.ChamberId, l.Bags)).ToList();
        var lotIds = requested.Select(l => l.LotId).Distinct().ToArray();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await stock.LockLotsAsync(lotIds, ct);
            var lots = await db.Lots.Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);
            var refs = lots.Values.ToDictionary(l => l.Id, l => new LotRef(l.Id, l.Number, l.FacilityId, l.CustomerId));
            var balances = await stock.LotChamberStockAsync(lotIds, null, ct);
            var lines = OutwardPosting.Validate(facility.Id, seller.Id, requested, refs, balances);

            // If the seller's season rent on a lot is billed on arrival, it is already the seller's: the buyer cannot be
            // made to pay it again.
            if (r.RentPaidBy == TransferRentPayer.Buyer && (seller.SeasonalRentDue ?? tenantDue) == SeasonalRentDue.OnInward)
            {
                var rates = await db.StorageRates.ToListAsync(ct);
                foreach (var lot in lots.Values.Where(l => !l.SeasonRentPrepaid))
                {
                    var receivedOn = BillingService.LocalDate(lot.ReceivedAt, BillingService.Zone("Asia/Karachi"));
                    if (RateResolver.Resolve(rates, lot.FacilityId, lot.CommodityId, lot.SeasonId, receivedOn)?.Basis == RateBasis.PerSeason)
                        throw new DomainException("rent_with_seller",
                            $"{seller.Code}'s season rent on lot {lot.Number} is billed on arrival, so it is already charged to the seller. Choose 'Seller pays'.");
                }
            }

            // The bags are security for the seller's debts, exactly as at the gate (A9): dues block a sale unless overridden.
            // When the seller pays the season rent on the sold bags, that rent is collected now too (D1).
            // When the store buys, nothing blocks: the price itself settles those dues first and only the rest is paid out (A47).
            var sellerPays = r.RentPaidBy == TransferRentPayer.Seller;
            var quote = await gateRent.QuoteAsync(seller.Id, sellerPays ? lines : [], at, sellerPaidSale: sellerPays, ct);
            var outstanding = quote.ToCollect;
            var cashPaidOut = 0m;
            if (r.StoreBuys) { cashPaidOut = StoreBuyRules.CashToPay(r.AgreedPrice!.Value, outstanding); outstanding = 0; }
            else DuesPolicy.Check(outstanding, r.OverrideDues, userMayOverrideDues, r.OverrideReason, quote.SeasonRentOnTheseBags);
            var overriding = outstanding > 0;

            var number = $"{facility.Code}-TRF-{await numbers.NextAsync($"transfer:{facility.Id}", ct):000000}";
            var transfer = new OwnershipTransfer
            {
                Number = number, TransferredAt = at, FacilityId = facility.Id, FromCustomerId = seller.Id, ToCustomerId = buyer.Id,
                RentPaidBy = r.RentPaidBy, AgreedPrice = r.AgreedPrice, Remarks = MoneyHelpers.Clean(r.Remarks),
                DuesAtIssue = overriding ? outstanding : 0, DuesOverridden = overriding, SeasonRentAtIssue = quote.SeasonRentOnTheseBags,
                DuesOverrideReason = overriding ? MoneyHelpers.Clean(r.OverrideReason) : null,
                CreatedByUserId = tenant.UserId, ClientRequestId = clientRequestId,
                IsStorePurchase = r.StoreBuys, CashPaidOut = cashPaidOut,
            };
            db.OwnershipTransfers.Add(transfer);
            if (r.StoreBuys)
            {
                var on = BillingService.LocalDate(at, BillingService.Zone("Asia/Karachi"));
                var bagCount = lines.Sum(l => l.Bags);
                db.LedgerEntries.Add(new LedgerEntry
                {
                    CustomerId = seller.Id, OccurredOn = on, Type = LedgerEntryType.StorePurchase, Credit = r.AgreedPrice!.Value,
                    DocumentId = transfer.Id, DocumentNumber = number,
                    // The rent itself is invoiced by the month's billing run, so say why the account may show a credit until then.
                    Description = quote.SeasonRentOnTheseBags > 0
                        ? $"Store bought {bagCount:N0} bags (season rent Rs {quote.SeasonRentOnTheseBags:N0} on them is billed this month)"
                        : $"Store bought {bagCount:N0} bags",
                });
                if (cashPaidOut > 0)
                    db.LedgerEntries.Add(new LedgerEntry
                    {
                        CustomerId = seller.Id, OccurredOn = on, Type = LedgerEntryType.StorePurchasePaidOut, Debit = cashPaidOut,
                        DocumentId = transfer.Id, DocumentNumber = number, Description = "Cash paid for the bags, after dues",
                    });
            }
            var i = 0;
            foreach (var line in lines)
            {
                i++;
                var source = lots[line.LotId];
                var newLot = new Lot
                {
                    Number = lines.Count == 1 ? number : $"{number}-{i}",
                    OwnershipTransferId = transfer.Id, ParentLotId = source.Id, FacilityId = source.FacilityId, CustomerId = buyer.Id,
                    CommodityId = source.CommodityId, SeasonId = source.SeasonId, ReceivedAt = source.ReceivedAt, OwnedFrom = at,
                    BagsReceived = line.Bags, BagMark = source.BagMark,
                    // Rent already settled upstream stays settled; otherwise it follows the choice made on this sale.
                    SeasonRentPrepaid = source.SeasonRentPrepaid || r.RentPaidBy == TransferRentPayer.Seller,
                };
                db.Lots.Add(newLot);
                transfer.Lines.Add(new OwnershipTransferLine { FromLotId = source.Id, ToLotId = newLot.Id, ChamberId = line.ChamberId, Bags = line.Bags });
                db.StockMovements.Add(Movement(source, seller.Id, line.ChamberId, StockMovementType.TransferOut, -line.Bags, at, transfer.Id, number));
                db.StockMovements.Add(Movement(newLot, buyer.Id, line.ChamberId, StockMovementType.TransferIn, line.Bags, at, transfer.Id, number));
            }
            db.AuditEntries.Add(Audit("transfer.posted", nameof(OwnershipTransfer), transfer.Id, null, new
            {
                transfer.Number, From = seller.Code, To = buyer.Code, Bags = lines.Sum(l => l.Bags), RentPaidBy = r.RentPaidBy.ToString(), r.AgreedPrice,
                StorePurchase = r.StoreBuys, CashPaidOut = cashPaidOut, DuesSettled = r.StoreBuys ? quote.ToCollect : 0,
            }));
            if (overriding)
                db.AuditEntries.Add(Audit(AuditActions.DuesOverride, nameof(OwnershipTransfer), transfer.Id, transfer.DuesOverrideReason,
                    new { transfer.Number, Outstanding = outstanding, SeasonRent = quote.SeasonRentOnTheseBags, quote.Balance, quote.EarlierSeasonRent, CustomerCode = seller.Code }));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return (await TransferAsync(transfer.Id, ct), true);
        }
        catch (DbUpdateException ex) when (clientRequestId is not null && ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            var id = await db.OwnershipTransfers.Where(x => x.ClientRequestId == clientRequestId).Select(x => x.Id).FirstOrDefaultAsync(ct);
            if (id == Guid.Empty) throw new ConflictException("duplicate", "Duplicate transfer.");
            return (await TransferAsync(id, ct), false);
        }
    }

    public async Task<OwnershipTransferDto> CancelTransferAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"SELECT 1 FROM ownership_transfers WHERE id = {id} FOR UPDATE", ct);
        var t = await db.OwnershipTransfers.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Transfer", id);
        if (t.Status == GatePassStatus.Cancelled) throw new ConflictException("already_cancelled", $"{t.Number} is already cancelled.");
        var lotIds = t.Lines.SelectMany(l => new[] { l.FromLotId, l.ToLotId }).Distinct().ToArray();
        await stock.LockLotsAsync(lotIds, ct);

        // Only while the buyer has done nothing with the bags: no outward, move, onward sale, count or reservation.
        var buyerLots = t.Lines.Select(l => l.ToLotId).ToArray();
        var other = await db.StockMovements.AnyAsync(m => buyerLots.Contains(m.LotId) && m.SourceDocumentId != t.Id, ct);
        var reserved = await db.StockReservations.AnyAsync(x => buyerLots.Contains(x.LotId) && x.Status == ReservationStatus.Active, ct);
        if (other || reserved)
            throw new DomainException("lot_in_use", $"The buyer has already used bags from {t.Number} (sent out, moved, sold or reserved). Undo that first.");

        var now = clock.GetUtcNow();
        var original = await db.StockMovements.Where(m => m.SourceDocumentId == t.Id
            && (m.Type == StockMovementType.TransferOut || m.Type == StockMovementType.TransferIn)).ToListAsync(ct);
        db.StockMovements.AddRange(OutwardPosting.Reversals(original, StockMovementType.TransferReversal, now));
        t.Status = GatePassStatus.Cancelled;
        t.CancelledAt = now;
        t.CancelledByUserId = tenant.UserId;
        t.CancelReason = reason.Trim();
        if (t.IsStorePurchase)
        {
            // Take back the whole price credit. The cash payout entry stays, so any cash already handed over is now owed back
            // by the seller; it is never written off.
            var today = BillingService.LocalDate(now, BillingService.Zone("Asia/Karachi"));
            db.LedgerEntries.Add(new LedgerEntry
            {
                CustomerId = t.FromCustomerId, OccurredOn = today, Type = LedgerEntryType.StorePurchaseReversal, Debit = t.AgreedPrice ?? 0,
                DocumentId = t.Id, DocumentNumber = t.Number,
                Description = t.CashPaidOut > 0
                    ? $"Store purchase cancelled ({t.CancelReason}); cash paid Rs {t.CashPaidOut:N0} is owed back"
                    : $"Store purchase cancelled ({t.CancelReason})",
            });
        }
        db.AuditEntries.Add(Audit("transfer.cancelled", nameof(OwnershipTransfer), t.Id, t.CancelReason, new { t.Number, Bags = t.TotalBags }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await TransferAsync(id, ct);
    }

    public async Task<OwnershipTransferDto> TransferAsync(Guid id, CancellationToken ct = default) =>
        (await ProjectTransfers(db.OwnershipTransfers.Where(x => x.Id == id)).ToListAsync(ct)).SingleOrDefault()
        ?? throw new NotFoundException("Transfer", id);

    public async Task<PagedResult<OwnershipTransferDto>> TransfersAsync(StockOperationQuery q, CancellationToken ct = default)
    {
        var query = db.OwnershipTransfers.AsQueryable();
        if (q.FacilityId is { } f) query = query.Where(x => x.FacilityId == f);
        if (q.CustomerId is { } c) query = query.Where(x => x.FromCustomerId == c || x.ToCustomerId == c);
        if (q.LotId is { } lot) query = query.Where(x => x.Lines.Any(l => l.FromLotId == lot || l.ToLotId == lot));
        if (q.From is { } from) { var s = DayStart(from); query = query.Where(x => x.TransferredAt >= s); }
        if (q.To is { } to) { var e = DayStart(to.AddDays(1)); query = query.Where(x => x.TransferredAt < e); }
        var total = await query.CountAsync(ct);
        var items = await ProjectTransfers(query.OrderByDescending(x => x.TransferredAt).ThenByDescending(x => x.Number)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<OwnershipTransferDto>(items, q.Page, q.PageSize, total);
    }

    private static IQueryable<OwnershipTransferDto> ProjectTransfers(IQueryable<OwnershipTransfer> q) => q.Select(x => new OwnershipTransferDto(
        x.Id, x.Number, x.TransferredAt, x.FacilityId, x.Facility!.Name, x.FromCustomerId, x.FromCustomer!.Name, x.FromCustomer.Code,
        x.ToCustomerId, x.ToCustomer!.Name, x.ToCustomer.Code, x.RentPaidBy, x.AgreedPrice, x.Remarks, x.DuesOverridden, x.DuesAtIssue,
        x.DuesOverrideReason, x.Status, x.CancelledAt, x.CancelReason, x.Lines.Sum(l => l.Bags),
        x.Lines.OrderBy(l => l.ToLot!.Number).Select(l => new OwnershipTransferLineDto(l.FromLotId, l.FromLot!.Number, l.ToLotId, l.ToLot!.Number,
            l.ChamberId, l.Chamber!.Code, l.Bags)).ToList(), x.SeasonRentAtIssue, x.IsStorePurchase, x.CashPaidOut));

    // ---------- Chamber moves ----------

    public async Task<(ChamberMoveDto Move, bool Created)> MoveAsync(CreateChamberMoveRequest r, string? clientRequestId, CancellationToken ct = default)
    {
        clientRequestId = MoneyHelpers.Key(clientRequestId);
        if (clientRequestId is not null && await db.ChamberMoves.Where(x => x.ClientRequestId == clientRequestId).Select(x => x.Id).FirstOrDefaultAsync(ct) is var found && found != Guid.Empty)
            return (await MoveDtoAsync(found, ct), false);
        var now = clock.GetUtcNow();
        var at = (r.MovedAt ?? now).ToUniversalTime();
        if (at > now + FutureTolerance) throw new DomainException("invalid_date", "Move time cannot be in the future.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await stock.LockLotsAsync([r.LotId], ct);
            var lot = await db.Lots.SingleOrDefaultAsync(l => l.Id == r.LotId, ct) ?? throw new NotFoundException("Lot", r.LotId);
            // Lock the destination like an inward pass does, so two moves cannot overfill it.
            await db.Database.ExecuteSqlAsync($"SELECT 1 FROM chambers WHERE id = {r.ToChamberId} FOR UPDATE", ct);
            var spaces = await stock.ChamberSpacesAsync([r.ToChamberId], ct);
            if (!spaces.TryGetValue(r.ToChamberId, out var dest) || dest.FacilityId != lot.FacilityId)
                throw new DomainException("invalid_chamber", "The destination chamber is not in this lot's facility.");
            if (!dest.IsActive) throw new DomainException("chamber_inactive", $"Chamber {dest.Code} is inactive.");
            var balances = await stock.LotChamberStockAsync([lot.Id], null, ct);
            StockOperationRules.ValidateMove(r.FromChamberId, r.ToChamberId, r.Bags, balances.GetValueOrDefault((lot.Id, r.FromChamberId)), lot.Number);
            if (dest.CapacityBags > 0 && dest.OccupiedBags + r.Bags > dest.CapacityBags)
                throw new DomainException("chamber_full",
                    $"Chamber {dest.Code} has room for {Math.Max(0, dest.CapacityBags - dest.OccupiedBags):N0} more bags, but {r.Bags:N0} were entered.");

            var facility = await db.Facilities.Where(f => f.Id == lot.FacilityId).Select(f => new { f.Id, f.Code }).SingleAsync(ct);
            var move = new ChamberMove
            {
                Number = $"{facility.Code}-MOV-{await numbers.NextAsync($"move:{facility.Id}", ct):000000}",
                MovedAt = at, FacilityId = facility.Id, LotId = lot.Id, FromChamberId = r.FromChamberId, ToChamberId = r.ToChamberId, Bags = r.Bags,
                Remarks = MoneyHelpers.Clean(r.Remarks), CreatedByUserId = tenant.UserId, ClientRequestId = clientRequestId,
            };
            db.ChamberMoves.Add(move);
            db.StockMovements.Add(Movement(lot, lot.CustomerId, r.FromChamberId, StockMovementType.TransferOut, -r.Bags, at, move.Id, move.Number));
            db.StockMovements.Add(Movement(lot, lot.CustomerId, r.ToChamberId, StockMovementType.TransferIn, r.Bags, at, move.Id, move.Number));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return (await MoveDtoAsync(move.Id, ct), true);
        }
        catch (DbUpdateException ex) when (clientRequestId is not null && ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (await MoveDtoAsync(await db.ChamberMoves.Where(x => x.ClientRequestId == clientRequestId).Select(x => x.Id).SingleAsync(ct), ct), false);
        }
    }

    public async Task<PagedResult<ChamberMoveDto>> MovesAsync(StockOperationQuery q, CancellationToken ct = default)
    {
        var query = db.ChamberMoves.AsQueryable();
        if (q.FacilityId is { } f) query = query.Where(x => x.FacilityId == f);
        if (q.CustomerId is { } c) query = query.Where(x => x.Lot!.CustomerId == c);
        if (q.LotId is { } lot) query = query.Where(x => x.LotId == lot);
        if (q.From is { } from) { var s = DayStart(from); query = query.Where(x => x.MovedAt >= s); }
        if (q.To is { } to) { var e = DayStart(to.AddDays(1)); query = query.Where(x => x.MovedAt < e); }
        var total = await query.CountAsync(ct);
        var items = await ProjectMoves(query.OrderByDescending(x => x.MovedAt).ThenByDescending(x => x.Number).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<ChamberMoveDto>(items, q.Page, q.PageSize, total);
    }

    private async Task<ChamberMoveDto> MoveDtoAsync(Guid id, CancellationToken ct) =>
        (await ProjectMoves(db.ChamberMoves.Where(x => x.Id == id)).ToListAsync(ct)).Single();

    private static IQueryable<ChamberMoveDto> ProjectMoves(IQueryable<ChamberMove> q) => q.Select(x => new ChamberMoveDto(
        x.Id, x.Number, x.MovedAt, x.LotId, x.Lot!.Number, x.Lot.CustomerId, x.Lot.Customer!.Name, x.FromChamberId, x.FromChamber!.Code,
        x.ToChamberId, x.ToChamber!.Code, x.Bags, x.Remarks));

    // ---------- Physical counts ----------

    public async Task<StockCountDto> CountAsync(CreateStockCountRequest r, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await stock.LockLotsAsync([r.LotId], ct);
        var lot = await db.Lots.SingleOrDefaultAsync(l => l.Id == r.LotId, ct) ?? throw new NotFoundException("Lot", r.LotId);
        var chamber = await db.Chambers.SingleOrDefaultAsync(c => c.Id == r.ChamberId && c.FacilityId == lot.FacilityId, ct)
                      ?? throw new DomainException("invalid_chamber", "That chamber is not in this lot's facility.");
        var balance = (await stock.LotChamberStockAsync([lot.Id], null, ct)).GetValueOrDefault((lot.Id, chamber.Id));
        var book = balance?.OnHand ?? 0;
        var diff = StockOperationRules.CountDifference(book, r.CountedBags, r.Reason);
        if (balance is not null && r.CountedBags < balance.HeldForOthers)
            throw new DomainException("stock_reserved", $"{balance.HeldForOthers:N0} bags of lot {lot.Number} are reserved here. Release the reservation before counting fewer.");

        var facility = await db.Facilities.Where(f => f.Id == lot.FacilityId).Select(f => new { f.Id, f.Code }).SingleAsync(ct);
        var count = new StockCount
        {
            Number = $"{facility.Code}-ADJ-{await numbers.NextAsync($"count:{facility.Id}", ct):000000}",
            CountedAt = clock.GetUtcNow(), FacilityId = facility.Id, LotId = lot.Id, ChamberId = chamber.Id, BookBags = book,
            CountedBags = r.CountedBags, Reason = r.Reason.Trim(), CreatedByUserId = tenant.UserId,
        };
        db.StockCounts.Add(count);
        db.StockMovements.Add(Movement(lot, lot.CustomerId, chamber.Id, StockMovementType.Adjustment, diff, count.CountedAt, count.Id, count.Number));
        db.AuditEntries.Add(Audit("stock.count_adjusted", nameof(StockCount), count.Id, count.Reason,
            new { count.Number, Lot = lot.Number, Chamber = chamber.Code, Book = book, Counted = r.CountedBags, Difference = diff }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (await ProjectCounts(db.StockCounts.Where(x => x.Id == count.Id)).ToListAsync(ct)).Single();
    }

    public async Task<PagedResult<StockCountDto>> CountsAsync(StockOperationQuery q, CancellationToken ct = default)
    {
        var query = db.StockCounts.AsQueryable();
        if (q.FacilityId is { } f) query = query.Where(x => x.FacilityId == f);
        if (q.CustomerId is { } c) query = query.Where(x => x.Lot!.CustomerId == c);
        if (q.LotId is { } lot) query = query.Where(x => x.LotId == lot);
        if (q.From is { } from) { var s = DayStart(from); query = query.Where(x => x.CountedAt >= s); }
        if (q.To is { } to) { var e = DayStart(to.AddDays(1)); query = query.Where(x => x.CountedAt < e); }
        var total = await query.CountAsync(ct);
        var items = await ProjectCounts(query.OrderByDescending(x => x.CountedAt).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)).ToListAsync(ct);
        return new PagedResult<StockCountDto>(items, q.Page, q.PageSize, total);
    }

    private IQueryable<StockCountDto> ProjectCounts(IQueryable<StockCount> q) => q.Select(x => new StockCountDto(
        x.Id, x.Number, x.CountedAt, x.LotId, x.Lot!.Number, x.Lot.CustomerId, x.Lot.Customer!.Name, x.ChamberId, x.Chamber!.Code,
        x.BookBags, x.CountedBags, x.CountedBags - x.BookBags, x.Reason,
        db.Users.Where(u => u.Id == x.CreatedByUserId).Select(u => u.FullName).FirstOrDefault()));

    // ---------- Helpers ----------

    /// <summary>The tenant's own stock account (A47), made on first use.</summary>
    private async Task<Guid> StoreAccountIdAsync(CancellationToken ct)
    {
        var id = await db.Customers.Where(c => c.IsStoreAccount).Select(c => c.Id).FirstOrDefaultAsync(ct);
        if (id != Guid.Empty) return id;
        var name = await db.Tenants.Where(t => t.Id == tenant.TenantId).Select(t => t.Name).SingleAsync(ct);
        var code = await db.Customers.AnyAsync(c => c.Code == StoreBuyRules.AccountCode, ct) ? StoreBuyRules.AccountCode + "-OWN" : StoreBuyRules.AccountCode;
        var account = new Customer { Code = code, Name = $"{name} (own stock)", Type = CustomerType.Company, IsStoreAccount = true };
        db.Customers.Add(account);
        await db.SaveChangesAsync(ct);
        db.AuditEntries.Add(Audit("customer.store_account_created", nameof(Customer), account.Id, null, new { account.Code }));
        await db.SaveChangesAsync(ct);
        return account.Id;
    }

    private static StockMovement Movement(Lot lot, Guid customerId, Guid chamberId, StockMovementType type, int bags, DateTimeOffset at, Guid docId, string docNumber) => new()
    {
        LotId = lot.Id, ChamberId = chamberId, FacilityId = lot.FacilityId, CustomerId = customerId, CommodityId = lot.CommodityId,
        Type = type, Bags = bags, OccurredAt = at, SourceDocumentId = docId, SourceDocumentNumber = docNumber,
    };

    private AuditEntry Audit(string action, string entityType, Guid id, string? reason, object data) => new()
    {
        Action = action, EntityType = entityType, EntityId = id, UserId = tenant.UserId, Reason = reason, Data = JsonSerializer.Serialize(data),
    };

    private static DateTimeOffset DayStart(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(5)).ToUniversalTime();
}
