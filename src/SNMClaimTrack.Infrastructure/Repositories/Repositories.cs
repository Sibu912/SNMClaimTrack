using Microsoft.EntityFrameworkCore;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Infrastructure.Persistence;

namespace SNMClaimTrack.Infrastructure.Repositories;

// Queries that load a single record for an update are tracked, so EF Core can detect the changes.
// List queries use AsNoTracking because they are read-only and faster without change tracking.

public sealed class ClientRepository(AppDbContext db) : IClientRepository
{
    public Task<Client?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Clients.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<Client>> SearchAsync(string? search, CancellationToken ct = default)
    {
        var query = db.Clients.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c =>
                c.FirstName.Contains(term) || c.LastName.Contains(term) || c.Email.Contains(term));
        }

        return await query.OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ToListAsync(ct);
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) =>
        db.Clients.AnyAsync(c => c.Email == email, ct);

    public Task<bool> AnyAsync(CancellationToken ct = default) => db.Clients.AnyAsync(ct);

    public void Add(Client client) => db.Clients.Add(client);
}

public sealed class PolicyRepository(AppDbContext db) : IPolicyRepository
{
    public Task<Policy?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Policies
            .Include(p => p.Client)
            .Include(p => p.Payments)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<Policy>> ListAsync(PolicyStatus? status, string? search, CancellationToken ct = default)
    {
        var query = db.Policies.AsNoTracking().Include(p => p.Client).AsQueryable();

        if (status is not null)
            query = query.Where(p => p.Status == status);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p =>
                p.PolicyNumber.Contains(term) || p.Client.FirstName.Contains(term) || p.Client.LastName.Contains(term));
        }

        return await query.OrderByDescending(p => p.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Policy>> ListByClientAsync(int clientId, CancellationToken ct = default) =>
        await db.Policies.AsNoTracking()
            .Include(p => p.Client)
            .Where(p => p.ClientId == clientId)
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(ct);

    public void Add(Policy policy) => db.Policies.Add(policy);
}

public sealed class ClaimRepository(AppDbContext db) : IClaimRepository
{
    public Task<Claim?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.Claims
            .Include(c => c.Policy).ThenInclude(p => p.Client)
            .Include(c => c.History)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<Claim>> ListAsync(ClaimStatus? status, int? policyId, CancellationToken ct = default)
    {
        var query = db.Claims.AsNoTracking()
            .Include(c => c.Policy).ThenInclude(p => p.Client)
            .AsQueryable();

        if (status is not null)
            query = query.Where(c => c.Status == status);

        if (policyId is not null)
            query = query.Where(c => c.PolicyId == policyId);

        return await query.OrderByDescending(c => c.SubmittedAtUtc).ToListAsync(ct);
    }

    public Task<int> CountSettledClaimsForClientSinceAsync(int clientId, DateOnly since, CancellationToken ct = default) =>
        db.Claims.CountAsync(c =>
            c.Policy.ClientId == clientId &&
            c.IncidentDate >= since &&
            (c.Status == ClaimStatus.Approved || c.Status == ClaimStatus.Paid), ct);

    public void Add(Claim claim) => db.Claims.Add(claim);
}

public sealed class SupportTicketRepository(AppDbContext db) : ISupportTicketRepository
{
    public Task<SupportTicket?> GetByIdAsync(int id, CancellationToken ct = default) =>
        db.SupportTickets.Include(t => t.Client).FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task<IReadOnlyList<SupportTicket>> ListAsync(TicketStatus? status, CancellationToken ct = default)
    {
        var query = db.SupportTickets.AsNoTracking().Include(t => t.Client).AsQueryable();

        if (status is not null)
            query = query.Where(t => t.Status == status);

        return await query.OrderBy(t => t.DueAtUtc).ToListAsync(ct);
    }

    public void Add(SupportTicket ticket) => db.SupportTickets.Add(ticket);
}
