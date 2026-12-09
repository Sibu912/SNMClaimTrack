using Microsoft.AspNetCore.Mvc;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Application.Services;
using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Api.Controllers;

[ApiController]
[Route("api/claims")]
[Produces("application/json")]
public sealed class ClaimsController(ClaimService claims) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ClaimSummaryDto>> List(
        [FromQuery] ClaimStatus? status, [FromQuery] int? policyId, CancellationToken ct) =>
        claims.ListAsync(status, policyId, ct);

    /// <summary>Claim details, full audit history, and the statuses it can move to next.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ClaimDetailDto> Get(int id, CancellationToken ct) => claims.GetAsync(id, ct);

    [HttpPost]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ClaimDetailDto>> Submit(SubmitClaimRequest request, CancellationToken ct)
    {
        var claim = await claims.SubmitAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = claim.Claim.Id }, claim);
    }

    /// <summary>
    /// Moves the claim to the next status. Send the Version from the last GET;
    /// a 409 means someone else changed the claim in the meantime.
    /// </summary>
    [HttpPost("{id:int}/transitions")]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<ClaimDetailDto> Transition(int id, TransitionClaimRequest request, CancellationToken ct) =>
        claims.TransitionAsync(id, request, ct);
}
