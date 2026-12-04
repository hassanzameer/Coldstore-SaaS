using ColdStore.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Persistence.Repositories;

/// <summary>
/// Thin repository over EF Core. Queries go through DbSet, so tenant filters always apply; there is deliberately
/// no way to ignore query filters from here (platform code uses AppDbContext directly).
/// </summary>
public interface IRepository<T> where T : Entity
{
    IQueryable<T> Query();
    Task<T?> FindAsync(Guid id, CancellationToken ct = default);
    void Add(T entity);
    void Remove(T entity);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

internal sealed class EfRepository<T>(AppDbContext db) : IRepository<T> where T : Entity
{
    public IQueryable<T> Query() => db.Set<T>();
    public Task<T?> FindAsync(Guid id, CancellationToken ct = default) => db.Set<T>().FirstOrDefaultAsync(e => e.Id == id, ct);
    public void Add(T entity) => db.Set<T>().Add(entity);
    public void Remove(T entity) => db.Set<T>().Remove(entity);
}

internal sealed class EfUnitOfWork(AppDbContext db) : IUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            return await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" } pg)
        {
            throw new ConflictException("duplicate", $"A record with the same unique value already exists ({pg.ConstraintName}).");
        }
    }
}
