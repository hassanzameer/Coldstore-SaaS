namespace ColdStore.Domain.Identity;

/// <summary>Role names. Tenant roles are scoped by the user's tenant; SuperAdmin is the platform operator.</summary>
public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Owner = "Owner";
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string Accountant = "Accountant";
    public const string Operator = "Operator";

    public static readonly string[] TenantRoles = [Owner, Admin, Manager, Accountant, Operator];
    public static readonly string[] All = [SuperAdmin, .. TenantRoles];

    /// <summary>Roles that may configure facilities, chambers, commodities and users.</summary>
    public const string Administrators = Owner + "," + Admin;

    /// <summary>Roles that set rates, run billing and void invoices or receipts.</summary>
    public const string Finance = Owner + "," + Admin + "," + Accountant;

    /// <summary>Roles that may take payments and hand out advances.</summary>
    public const string Cashiers = Owner + "," + Admin + "," + Manager + "," + Accountant;

    /// <summary>Roles that may cancel posted gate passes.</summary>
    public const string Supervisors = Owner + "," + Admin + "," + Manager;

    /// <summary>Roles that record gate activity and register customers at the gate.</summary>
    public const string GateStaff = Owner + "," + Admin + "," + Manager + "," + Operator;
}
