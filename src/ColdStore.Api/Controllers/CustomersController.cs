using ColdStore.Api.Auth;
using ColdStore.Domain.Identity;
using ColdStore.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ColdStore.Api.Controllers;

/// <summary>Stock owners (farmers, traders, companies).</summary>
[ApiController]
[Route("api/customers")]
[Authorize(Policy = AppClaims.TenantPolicy)]
public sealed class CustomersController(ICustomerService customers) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<CustomerDto>> List([FromQuery] CustomerQuery query, CancellationToken ct) => customers.ListAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<CustomerDto> Get(Guid id, CancellationToken ct) => customers.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = Roles.GateStaff)]
    public async Task<ActionResult<CustomerDto>> Create(SaveCustomerRequest request, CancellationToken ct)
    {
        var c = await customers.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = c.Id }, c);
    }

    [HttpPut("{id:guid}"), Authorize(Roles = Roles.Administrators + "," + Roles.Manager)]
    public Task<CustomerDto> Update(Guid id, SaveCustomerRequest request, CancellationToken ct) => customers.UpdateAsync(id, request, ct);
}
