using Microsoft.AspNetCore.Mvc;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Application.Services;

namespace SNMClaimTrack.Api.Controllers;

[ApiController]
[Route("api/quotes")]
[Produces("application/json")]
public sealed class QuotesController(PolicyService policies) : ControllerBase
{
    /// <summary>Prices a policy without saving anything, and shows the premium breakdown.</summary>
    [HttpPost]
    [ProducesResponseType<QuoteResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public QuoteResponse Calculate(QuoteRequest request) => policies.Quote(request);
}
