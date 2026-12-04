using ColdStore.Domain.Common;
using ColdStore.Domain.Customers;
using ColdStore.Infrastructure.Persistence;
using ColdStore.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ColdStore.Infrastructure.Services;

public interface ICustomerService
{
    Task<PagedResult<CustomerDto>> ListAsync(CustomerQuery query, CancellationToken ct = default);
    Task<CustomerDto> GetAsync(Guid id, CancellationToken ct = default);
    Task<CustomerDto> CreateAsync(SaveCustomerRequest request, CancellationToken ct = default);
    Task<CustomerDto> UpdateAsync(Guid id, SaveCustomerRequest request, CancellationToken ct = default);
}

internal sealed class CustomerService(IRepository<Customer> customers, IDocumentNumberer numbers, IUnitOfWork uow) : ICustomerService
{
    public async Task<PagedResult<CustomerDto>> ListAsync(CustomerQuery q, CancellationToken ct = default)
    {
        var query = customers.Query().Where(c => q.IncludeInactive || c.IsActive);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = $"%{q.Search.Trim()}%";
            var digits = new string(q.Search.Where(char.IsDigit).ToArray());
            query = query.Where(c => EF.Functions.ILike(c.Name, term) || EF.Functions.ILike(c.Code, term)
                                     || (c.Village != null && EF.Functions.ILike(c.Village, term))
                                     || (c.NameUr != null && EF.Functions.ILike(c.NameUr, term))
                                     || (digits.Length >= 4 && ((c.Phone != null && c.Phone.Contains(digits)) || (c.Cnic != null && c.Cnic.Contains(digits)))));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(c => c.Name).ThenBy(c => c.Code)
            .Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).Select(c => ToDto(c)).ToListAsync(ct);
        return new PagedResult<CustomerDto>(items, q.Page, q.PageSize, total);
    }

    public async Task<CustomerDto> GetAsync(Guid id, CancellationToken ct = default) =>
        ToDto(await customers.FindAsync(id, ct) ?? throw new NotFoundException("Customer", id));

    public async Task<CustomerDto> CreateAsync(SaveCustomerRequest r, CancellationToken ct = default)
    {
        var code = string.IsNullOrWhiteSpace(r.Code) ? $"C-{await numbers.NextAsync("customer", ct):0000}" : r.Code.Trim().ToUpperInvariant();
        var c = new Customer { Code = code, Name = r.Name.Trim() };
        Apply(c, r);
        customers.Add(c);
        await uow.SaveChangesAsync(ct);
        return ToDto(c);
    }

    public async Task<CustomerDto> UpdateAsync(Guid id, SaveCustomerRequest r, CancellationToken ct = default)
    {
        var c = await customers.FindAsync(id, ct) ?? throw new NotFoundException("Customer", id);
        c.Name = r.Name.Trim();
        if (!string.IsNullOrWhiteSpace(r.Code)) c.Code = r.Code.Trim().ToUpperInvariant();
        Apply(c, r);
        await uow.SaveChangesAsync(ct);
        return ToDto(c);
    }

    private static void Apply(Customer c, SaveCustomerRequest r)
    {
        c.NameUr = Clean(r.NameUr);
        c.FatherName = Clean(r.FatherName);
        c.Cnic = r.Cnic is null ? null : new string(r.Cnic.Where(char.IsDigit).ToArray());
        c.Phone = Clean(r.Phone);
        c.Village = Clean(r.Village);
        c.City = Clean(r.City);
        c.Type = r.Type;
        c.IsActive = r.IsActive;
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    internal static CustomerDto ToDto(Customer c) =>
        new(c.Id, c.Code, c.Name, c.NameUr, c.FatherName, c.Cnic, c.Phone, c.Village, c.City, c.Type, c.IsActive);
}
