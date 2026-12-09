using Microsoft.AspNetCore.Mvc;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Application.Services;
using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Api.Controllers;

[ApiController]
[Route("api/tickets")]
[Produces("application/json")]
public sealed class TicketsController(TicketService tickets) : ControllerBase
{
    /// <summary>Lists support tickets, breached ones first. Use breachedOnly=true for the SLA exceptions list.</summary>
    [HttpGet]
    public Task<IReadOnlyList<TicketDto>> List(
        [FromQuery] TicketStatus? status, [FromQuery] bool breachedOnly, CancellationToken ct) =>
        tickets.ListAsync(status, breachedOnly, ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<TicketDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<TicketDto> Get(int id, CancellationToken ct) => tickets.GetAsync(id, ct);

    [HttpPost]
    [ProducesResponseType<TicketDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TicketDto>> Create(CreateTicketRequest request, CancellationToken ct)
    {
        var ticket = await tickets.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = ticket.Id }, ticket);
    }

    [HttpPost("{id:int}/start")]
    public Task<TicketDto> Start(int id, CancellationToken ct) => tickets.StartAsync(id, ct);

    [HttpPost("{id:int}/resolve")]
    public Task<TicketDto> Resolve(int id, ResolveTicketRequest request, CancellationToken ct) =>
        tickets.ResolveAsync(id, request, ct);
}
