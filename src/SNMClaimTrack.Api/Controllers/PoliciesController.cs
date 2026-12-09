using Microsoft.AspNetCore.Mvc;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Application.Services;
using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Api.Controllers;

[ApiController]
[Route("api/policies")]
[Produces("application/json")]
public sealed class PoliciesController(PolicyService policies) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PolicySummaryDto>> List(
        [FromQuery] PolicyStatus? status, [FromQuery] string? search, CancellationToken ct) =>
        policies.ListAsync(status, search, ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<PolicyDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<PolicyDetailDto> Get(int id, CancellationToken ct) => policies.GetAsync(id, ct);

    /// <summary>Underwrites and issues a new policy, priced from the client's age and claims history.</summary>
    [HttpPost]
    [ProducesResponseType<PolicyDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PolicyDetailDto>> Create(CreatePolicyRequest request, CancellationToken ct)
    {
        var policy = await policies.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = policy.Policy.Id }, policy);
    }

    [HttpPost("{id:int}/payments")]
    [ProducesResponseType<PolicyDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<PolicyDetailDto> RecordPayment(int id, RecordPaymentRequest request, CancellationToken ct) =>
        policies.RecordPaymentAsync(id, request, ct);

    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType<PolicyDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<PolicyDetailDto> Cancel(int id, CancellationToken ct) => policies.CancelAsync(id, ct);
}
