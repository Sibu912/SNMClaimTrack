using Microsoft.Extensions.Logging;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;

namespace SNMClaimTrack.Application.Services;

public sealed class TicketService(
    IClientRepository clients,
    ISupportTicketRepository tickets,
    IUnitOfWork unitOfWork,
    TimeProvider time,
    ILogger<TicketService> logger)
{
    // Always UTC. Using DateTime.Now here was the cause of RCA-001.
    private DateTime NowUtc => time.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<TicketDto>> ListAsync(
        TicketStatus? status, bool breachedOnly, CancellationToken ct = default)
    {
        var now = NowUtc;
        var results = await tickets.ListAsync(status, ct);

        return results
            .Select(t => t.ToDto(now))
            .Where(t => !breachedOnly || t.IsBreached)
            .OrderByDescending(t => t.IsBreached && t.Status != TicketStatus.Resolved)
            .ThenBy(t => t.Status == TicketStatus.Resolved)
            .ThenBy(t => t.DueAtUtc)
            .ToList();
    }

    public async Task<TicketDto> GetAsync(int id, CancellationToken ct = default)
    {
        var ticket = await tickets.GetByIdAsync(id, ct) ?? throw new NotFoundException("Ticket", id);
        return ticket.ToDto(NowUtc);
    }

    public async Task<TicketDto> CreateAsync(CreateTicketRequest request, CancellationToken ct = default)
    {
        Client? client = null;
        if (request.ClientId is int clientId)
            client = await clients.GetByIdAsync(clientId, ct) ?? throw new NotFoundException("Client", clientId);

        var ticket = SupportTicket.Open(
            ReferenceNumbers.Create("TKT", NowUtc), request.Subject, request.Description,
            request.Priority, client, NowUtc);

        tickets.Add(ticket);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation("Ticket {TicketNumber} opened ({Priority}), due {DueAtUtc:u}",
            ticket.TicketNumber, ticket.Priority, ticket.DueAtUtc);

        return ticket.ToDto(NowUtc);
    }

    public async Task<TicketDto> StartAsync(int id, CancellationToken ct = default)
    {
        var ticket = await tickets.GetByIdAsync(id, ct) ?? throw new NotFoundException("Ticket", id);
        ticket.StartWork();
        await unitOfWork.SaveChangesAsync(ct);
        return ticket.ToDto(NowUtc);
    }

    public async Task<TicketDto> ResolveAsync(int id, ResolveTicketRequest request, CancellationToken ct = default)
    {
        var ticket = await tickets.GetByIdAsync(id, ct) ?? throw new NotFoundException("Ticket", id);
        var now = NowUtc;

        ticket.Resolve(request.ResolutionNotes, now);
        await unitOfWork.SaveChangesAsync(ct);

        var breached = ticket.IsBreached(now);
        if (breached)
            logger.LogWarning("Ticket {TicketNumber} resolved AFTER its SLA (due {DueAtUtc:u})", ticket.TicketNumber, ticket.DueAtUtc);
        else
            logger.LogInformation("Ticket {TicketNumber} resolved within SLA", ticket.TicketNumber);

        return ticket.ToDto(now);
    }
}
