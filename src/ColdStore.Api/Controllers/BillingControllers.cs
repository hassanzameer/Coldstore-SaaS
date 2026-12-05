using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Storage rates per bag (per season, per 30 days or per day).</summary>
[ApiController]
[Route("api/rates")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class RatesController(IBillingService billing) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<StorageRateDto>> List(CancellationToken ct) => billing.RatesAsync(ct);

    [HttpPost, Authorize(Roles = Roles.Finance)]
    public async Task<ActionResult<StorageRateDto>> Create(SaveStorageRateRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await billing.CreateRateAsync(request, ct));

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Finance)]
    public Task<StorageRateDto> Update(Guid id, SaveStorageRateRequest request, CancellationToken ct) => billing.UpdateRateAsync(id, request, ct);
}

/// <summary>Billing settings and monthly billing runs.</summary>
[ApiController]
[Route("api/billing")]
[Authorize(Policy = AppClaims.TenantPolicy, Roles = Roles.Finance)]
public sealed class BillingController(IBillingService billing) : ControllerBase
{
    [HttpGet("settings")]
    public Task<BillingSettingsDto> Settings(CancellationToken ct) => billing.SettingsAsync(ct);

    [HttpPut("settings")]
    public Task<BillingSettingsDto> UpdateSettings(BillingSettingsDto settings, CancellationToken ct) => billing.UpdateSettingsAsync(settings, ct);

    /// <summary>Bill a month. Safe to repeat: a repeat only invoices charges that are not on a live invoice yet.</summary>
    [HttpPost("runs")]
    public Task<BillingRunResult> Run(RunBillingRequest request, CancellationToken ct) => billing.RunAsync(request, ct);
}

[ApiController]
[Route("api/invoices")]
[Authorize(Policy = AppClaims.TenantPolicy, Roles = Roles.Cashiers)]
public sealed class InvoicesController(IBillingService billing) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<InvoiceSummaryDto>> List([FromQuery] InvoiceQuery query, CancellationToken ct) => billing.InvoicesAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<InvoiceDto> Get(Guid id, CancellationToken ct) => billing.InvoiceAsync(id, ct);

    [HttpPost("{id:guid}/void"), Authorize(Roles = Roles.Finance)]
    public Task<InvoiceDto> Void(Guid id, VoidRequest request, CancellationToken ct) => billing.VoidInvoiceAsync(id, request.Reason, ct);
}

/// <summary>Money received from customers. Send an <c>Idempotency-Key</c> header so a retry cannot record a receipt twice.</summary>
[ApiController]
[Route("api/payments")]
[Authorize(Policy = AppClaims.TenantPolicy, Roles = Roles.Cashiers)]
public sealed class PaymentsController(IAccountsService accounts) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<PaymentDto>> List([FromQuery] MoneyQuery query, CancellationToken ct) => accounts.PaymentsAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<PaymentDto> Get(Guid id, CancellationToken ct) => accounts.PaymentAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<PaymentDto>> Create(RecordPaymentRequest request, [FromHeader(Name = "Idempotency-Key")] string? key, CancellationToken ct)
    {
        var (payment, created) = await accounts.RecordPaymentAsync(request, key, ct);
        return created ? CreatedAtAction(nameof(Get), new { id = payment.Id }, payment) : Ok(payment);
    }

    [HttpPost("{id:guid}/void"), Authorize(Roles = Roles.Finance)]
    public Task<PaymentDto> Void(Guid id, VoidRequest request, CancellationToken ct) => accounts.VoidPaymentAsync(id, request.Reason, ct);
}

/// <summary>Cash advances lent to customers against their stored stock.</summary>
[ApiController]
[Route("api/advances")]
[Authorize(Policy = AppClaims.TenantPolicy, Roles = Roles.Cashiers)]
public sealed class AdvancesController(IAccountsService accounts) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AdvanceDto>> List([FromQuery] MoneyQuery query, CancellationToken ct) => accounts.AdvancesAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<AdvanceDto> Get(Guid id, CancellationToken ct) => accounts.AdvanceAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<AdvanceDto>> Create(RecordAdvanceRequest request, [FromHeader(Name = "Idempotency-Key")] string? key, CancellationToken ct)
    {
        var (advance, created) = await accounts.RecordAdvanceAsync(request, key, ct);
        return created ? CreatedAtAction(nameof(Get), new { id = advance.Id }, advance) : Ok(advance);
    }

    [HttpPost("{id:guid}/void"), Authorize(Roles = Roles.Finance)]
    public Task<AdvanceDto> Void(Guid id, VoidRequest request, CancellationToken ct) => accounts.VoidAdvanceAsync(id, request.Reason, ct);
}

[ApiController]
[Authorize(Policy = AppClaims.TenantPolicy, Roles = Roles.Cashiers)]
public sealed class AccountsController(IAccountsService accounts) : ControllerBase
{
    /// <summary>Customer account statement with running balance.</summary>
    [HttpGet("api/customers/{customerId:guid}/statement")]
    public Task<CustomerStatementDto> Statement(Guid customerId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        accounts.StatementAsync(customerId, from, to, ct);

    /// <summary>Who owes what, aged 0–30 / 31–60 / 61–90 / 90+ days, plus customers in credit.</summary>
    [HttpGet("api/receivables")]
    public Task<ReceivablesDto> Receivables(CancellationToken ct) => accounts.ReceivablesAsync(ct);
}

/// <summary>
/// One cheque or transfer from a buyer, split across the parties whose stock was bought. Each share is credited to the
/// party's account or paid out to them. Send an <c>Idempotency-Key</c> header so a retry cannot record it twice.
/// </summary>
[ApiController]
[Route("api/collections")]
[Authorize(Policy = AppClaims.TenantPolicy, Roles = Roles.Cashiers)]
public sealed class CollectionsController(ICollectionService collections) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<CollectionDto>> List([FromQuery] CollectionQuery query, CancellationToken ct) => collections.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<CollectionDto> Get(Guid id, CancellationToken ct) => collections.GetAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<CollectionDto>> Create(RecordCollectionRequest request, [FromHeader(Name = "Idempotency-Key")] string? key, CancellationToken ct)
    {
        var (collection, created) = await collections.RecordAsync(request, key, ct);
        return created ? CreatedAtAction(nameof(Get), new { id = collection.Id }, collection) : Ok(collection);
    }

    /// <summary>
    /// Reverse the whole collection, e.g. when the cheque bounces. Credited shares are reversed. If any share was already
    /// paid out, <c>recovery</c> must say who owes that cash back (FromParties or FromPayer).
    /// </summary>
    [HttpPost("{id:guid}/void"), Authorize(Roles = Roles.Finance)]
    public Task<CollectionDto> Void(Guid id, VoidCollectionRequest request, CancellationToken ct) =>
        collections.VoidAsync(id, request.Reason, request.Recovery, ct);
}

/// <summary>Dates by which money is expected from a customer (advance repayments, the rest of a part-payment).</summary>
[ApiController]
[Route("api/reminders")]
[Authorize(Policy = AppClaims.TenantPolicy, Roles = Roles.Cashiers)]
public sealed class RemindersController(IReminderService reminders) : ControllerBase
{
    /// <summary>Open reminders by due date. <c>dueWithinDays=0</c> lists those due today or overdue.</summary>
    [HttpGet]
    public Task<IReadOnlyList<ReminderDto>> List([FromQuery] ReminderQuery query, CancellationToken ct) => reminders.ListAsync(query, ct);

    [HttpPost]
    public async Task<ActionResult<ReminderDto>> Create(CreateReminderRequest request, CancellationToken ct)
    {
        var r = await reminders.CreateAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, r);
    }

    /// <summary>Move the due date or change the amount or note.</summary>
    [HttpPut("{id:guid}")]
    public Task<ReminderDto> Update(Guid id, UpdateReminderRequest request, CancellationToken ct) => reminders.UpdateAsync(id, request, ct);

    /// <summary>Close as Done (collected) or Cancelled.</summary>
    [HttpPost("{id:guid}/close")]
    public Task<ReminderDto> Close(Guid id, CloseReminderRequest request, CancellationToken ct) => reminders.CloseAsync(id, request.Outcome, ct);
}
