using Microsoft.AspNetCore.Mvc;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Application.Services;

namespace SNMClaimTrack.Api.Controllers;

[ApiController]
[Route("api/clients")]
[Produces("application/json")]
public sealed class ClientsController(ClientService clients) : ControllerBase
{
    /// <summary>Lists clients, optionally filtered by name or email.</summary>
    [HttpGet]
    public Task<IReadOnlyList<ClientDto>> Search([FromQuery] string? search, CancellationToken ct) =>
        clients.SearchAsync(search, ct);

    [HttpGet("{id:int}")]
    [ProducesResponseType<ClientDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ClientDto> Get(int id, CancellationToken ct) => clients.GetAsync(id, ct);

    [HttpPost]
    [ProducesResponseType<ClientDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ClientDto>> Create(CreateClientRequest request, CancellationToken ct)
    {
        var client = await clients.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = client.Id }, client);
    }
}
