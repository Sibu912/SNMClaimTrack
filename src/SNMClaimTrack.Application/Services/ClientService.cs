using Microsoft.Extensions.Logging;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Exceptions;

namespace SNMClaimTrack.Application.Services;

public sealed class ClientService(
    IClientRepository clients,
    IUnitOfWork unitOfWork,
    TimeProvider time,
    ILogger<ClientService> logger)
{
    private DateTime NowUtc => time.GetUtcNow().UtcDateTime;
    private DateOnly Today => DateOnly.FromDateTime(NowUtc);

    public async Task<IReadOnlyList<ClientDto>> SearchAsync(string? search, CancellationToken ct = default)
    {
        var results = await clients.SearchAsync(search, ct);
        return results.Select(c => c.ToDto(Today)).ToList();
    }

    public async Task<ClientDto> GetAsync(int id, CancellationToken ct = default)
    {
        var client = await clients.GetByIdAsync(id, ct) ?? throw new NotFoundException("Client", id);
        return client.ToDto(Today);
    }

    public async Task<ClientDto> CreateAsync(CreateClientRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await clients.EmailExistsAsync(email, ct))
            throw new DomainException($"A client with email '{email}' already exists.");

        var client = Client.Create(
            request.FirstName, request.LastName, email, request.Phone,
            request.DateOfBirth, request.Suburb, NowUtc);

        clients.Add(client);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation("Client {ClientId} ({Email}) created", client.Id, client.Email);
        return client.ToDto(Today);
    }
}
