using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Application.Abstractions;

// The application layer only talks to these interfaces. Infrastructure implements them with
// EF Core + SQL Server; the unit tests implement them in memory. That keeps business logic
// testable without a database.

public interface IClientRepository
{
    Task<Client?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Client>> SearchAsync(string? search, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);
    Task<bool> AnyAsync(CancellationToken ct = default);
    void Add(Client client);
}

public interface IPolicyRepository
{
    /// <summary>Loads the policy with its client and premium payments.</summary>
    Task<Policy?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Policy>> ListAsync(PolicyStatus? status, string? search, CancellationToken ct = default);
    Task<IReadOnlyList<Policy>> ListByClientAsync(int clientId, CancellationToken ct = default);
    void Add(Policy policy);
}

public interface IClaimRepository
{
    /// <summary>Loads the claim with its policy, client and full status history.</summary>
    Task<Claim?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Claim>> ListAsync(ClaimStatus? status, int? policyId, CancellationToken ct = default);

    /// <summary>Approved or paid claims on any of the client's policies with an incident on or after <paramref name="since"/>.</summary>
    Task<int> CountSettledClaimsForClientSinceAsync(int clientId, DateOnly since, CancellationToken ct = default);
    void Add(Claim claim);
}

public interface ISupportTicketRepository
{
    Task<SupportTicket?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<SupportTicket>> ListAsync(TicketStatus? status, CancellationToken ct = default);
    void Add(SupportTicket ticket);
}

/// <summary>Read-only aggregate queries for the dashboard. Run as SQL GROUP BYs in production.</summary>
public interface IReportQueries
{
    Task<IReadOnlyList<ClaimsByStatusRow>> ClaimsByStatusAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ProductAmountRow>> PremiumsCollectedByProductAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ProductAmountRow>> ClaimsPaidByProductAsync(CancellationToken ct = default);
    Task<DashboardCounts> CountsAsync(DateTime nowUtc, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    /// <summary>
    /// Saves all pending changes in one transaction. Throws <see cref="Domain.Exceptions.ConcurrencyConflictException"/>
    /// if another user changed the same record first.
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct = default);
}
