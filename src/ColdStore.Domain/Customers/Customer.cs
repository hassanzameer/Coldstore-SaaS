using ColdStore.Domain.Billing;
using ColdStore.Domain.Common;

namespace ColdStore.Domain.Customers;

public enum CustomerType
{
    Farmer = 0,
    Trader = 1,
    Company = 2,
}

/// <summary>A stock owner: the farmer, trader or company whose bags are stored.</summary>
public class Customer : TenantEntity
{
    /// <summary>Short account code shown on gate passes and ledgers, unique per tenant (e.g. "C-0042").</summary>
    public required string Code { get; set; }
    public required string Name { get; set; }
    public string? NameUr { get; set; }
    /// <summary>Father's name ("s/o"), commonly used to tell farmers with the same name apart.</summary>
    public string? FatherName { get; set; }
    /// <summary>National identity card number, 13 digits, stored without dashes.</summary>
    public string? Cnic { get; set; }
    public string? Phone { get; set; }
    public string? Village { get; set; }
    public string? City { get; set; }
    public CustomerType Type { get; set; } = CustomerType.Farmer;
    public bool IsActive { get; set; } = true;
    /// <summary>Overrides the tenant's <see cref="Tenants.Tenant.SeasonalRentDue"/> for this customer (e.g. a trusted trader).</summary>
    public SeasonalRentDue? SeasonalRentDue { get; set; }
    /// <summary>
    /// The cold store's own stock account: bags the store bought from customers (decision A47). One per tenant, made on
    /// the first purchase. It is never billed rent and never blocked at the gate.
    /// </summary>
    public bool IsStoreAccount { get; set; }
}
