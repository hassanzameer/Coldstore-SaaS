using ColdStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public sealed record AuditEntryDto(Guid Id, DateTimeOffset At, string Action, string EntityType, Guid EntityId, Guid? UserId, string? UserName,
    string? Reason, string? Data);

public sealed record AuditQuery : PageQuery
{
    /// <summary>Exact action, e.g. "outward.dues_override", or a prefix ending in '.', e.g. "user.".</summary>
    public string? Action { get; init; }
    public Guid? EntityId { get; init; }
    public Guid? UserId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
}

public interface IAuditService
{
    Task<PagedResult<AuditEntryDto>> ListAsync(AuditQuery query, CancellationToken ct = default);
}

/// <summary>Read side of the store's audit log: overrides, cancellations, voids, staff changes and corrections.</summary>
internal sealed class AuditService(AppDbContext db) : IAuditService
{
    public async Task<PagedResult<AuditEntryDto>> ListAsync(AuditQuery q, CancellationToken ct = default)
    {
        var query = db.AuditEntries.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q.Action))
        {
            var a = q.Action.Trim();
            query = a.EndsWith('.') ? query.Where(e => e.Action.StartsWith(a)) : query.Where(e => e.Action == a);
        }
        if (q.EntityId is { } id) query = query.Where(e => e.EntityId == id);
        if (q.UserId is { } u) query = query.Where(e => e.UserId == u);
        if (q.From is { } f) { var start = DayStart(f); query = query.Where(e => e.CreatedAt >= start); }
        if (q.To is { } t) { var end = DayStart(t.AddDays(1)); query = query.Where(e => e.CreatedAt < end); }
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(e => e.CreatedAt).Skip((q.Page - 1) * q.PageSize).Take(q.PageSize)
            .Select(e => new AuditEntryDto(e.Id, e.CreatedAt, e.Action, e.EntityType, e.EntityId, e.UserId,
                db.Users.Where(x => x.Id == e.UserId).Select(x => x.FullName).FirstOrDefault(), e.Reason, e.Data))
            .ToListAsync(ct);
        return new PagedResult<AuditEntryDto>(rows, q.Page, q.PageSize, total);
    }

    private static DateTimeOffset DayStart(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(5)).ToUniversalTime();
}
