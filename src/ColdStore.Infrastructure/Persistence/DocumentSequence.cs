using ColdStore.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Persistence;

/// <summary>Per-tenant counters for human document numbers (gate passes, customer codes, invoices).</summary>
public class DocumentSequence : TenantEntity
{
    public required string Key { get; set; }
    public long NextValue { get; set; }
}

public interface IDocumentNumberer
{
    /// <summary>Atomically reserves the next number for <paramref name="key"/>. Gaps are possible if a transaction rolls back.</summary>
    Task<long> NextAsync(string key, CancellationToken ct = default);
}

internal sealed class DocumentNumberer(AppDbContext db, Tenancy.ITenantContext tenant) : IDocumentNumberer
{
    public async Task<long> NextAsync(string key, CancellationToken ct = default)
    {
        var tenantId = tenant.TenantId ?? throw new InvalidOperationException("No tenant in context.");
        // Single statement upsert: concurrent callers serialise on the row lock, so numbers are never duplicated.
        var values = await db.Database.SqlQuery<long>($"""
            INSERT INTO document_sequences (id, tenant_id, key, next_value, created_at)
            VALUES ({Guid.CreateVersion7()}, {tenantId}, {key}, 2, now())
            ON CONFLICT (tenant_id, key) DO UPDATE SET next_value = document_sequences.next_value + 1, updated_at = now()
            RETURNING next_value - 1 AS "Value"
            """).ToListAsync(ct);
        return values.Single();
    }
}
