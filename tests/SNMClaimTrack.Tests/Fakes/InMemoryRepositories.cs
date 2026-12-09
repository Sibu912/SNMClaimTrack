using System.Reflection;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;

namespace SNMClaimTrack.Tests.Fakes;

/// <summary>
/// An in-memory stand-in for the database so services can be tested without SQL Server.
/// Ids are assigned the way SQL Server IDENTITY columns would assign them.
/// </summary>
public sealed class InMemoryDatabase
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Type, int> _nextIds = [];

    public List<Client> Clients { get; } = [];
    public List<Policy> Policies { get; } = [];
    public List<Claim> Claims { get; } = [];
    public List<SupportTicket> Tickets { get; } = [];

    public int SaveCount { get; private set; }

    /// <summary>Set to make the next save behave like EF Core detecting a concurrent update.</summary>
    public bool FailNextSaveWithConcurrencyConflict { get; set; }

    public void Insert<T>(List<T> table, T entity) where T : class
    {
        lock (_gate)
        {
            AssignId(entity);
            table.Add(entity);
        }
    }

    public void Save()
    {
        lock (_gate)
        {
            if (FailNextSaveWithConcurrencyConflict)
            {
                FailNextSaveWithConcurrencyConflict = false;
                throw new ConcurrencyConflictException("Simulated concurrent update.");
            }

            // Child rows get their ids on save, like EF Core inserting them.
            foreach (var payment in Policies.SelectMany(p => p.Payments)) AssignId(payment);
            foreach (var change in Claims.SelectMany(c => c.History)) AssignId(change);
            SaveCount++;
        }
    }

    private void AssignId(object entity)
    {
        var idProperty = entity.GetType().GetProperty("Id", BindingFlags.Public | BindingFlags.Instance)!;
        if ((int)idProperty.GetValue(entity)! != 0) return;

        // One counter per table, like a SQL Server IDENTITY column.
        var next = _nextIds.GetValueOrDefault(entity.GetType()) + 1;
        _nextIds[entity.GetType()] = next;
        idProperty.SetValue(entity, next);
    }
}

public sealed class InMemoryUnitOfWork(InMemoryDatabase db) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        db.Save();
        return Task.CompletedTask;
    }
}

public sealed class InMemoryClientRepository(InMemoryDatabase db) : IClientRepository
{
    public Task<Client?> GetByIdAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(db.Clients.FirstOrDefault(c => c.Id == id));

    public Task<IReadOnlyList<Client>> SearchAsync(string? search, CancellationToken ct = default)
    {
        var term = search?.Trim() ?? string.Empty;
        IReadOnlyList<Client> result = db.Clients
            .Where(c => term.Length == 0
                        || c.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || c.LastName.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || c.Email.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.LastName).ThenBy(c => c.FirstName)
            .ToList();
        return Task.FromResult(result);
    }

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) =>
        Task.FromResult(db.Clients.Any(c => c.Email == email));

    public Task<bool> AnyAsync(CancellationToken ct = default) => Task.FromResult(db.Clients.Count > 0);

    public void Add(Client client) => db.Insert(db.Clients, client);
}

public sealed class InMemoryPolicyRepository(InMemoryDatabase db) : IPolicyRepository
{
    public Task<Policy?> GetByIdAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(db.Policies.FirstOrDefault(p => p.Id == id));

    public Task<IReadOnlyList<Policy>> ListAsync(PolicyStatus? status, string? search, CancellationToken ct = default)
    {
        var term = search?.Trim() ?? string.Empty;
        IReadOnlyList<Policy> result = db.Policies
            .Where(p => status is null || p.Status == status)
            .Where(p => term.Length == 0
                        || p.PolicyNumber.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || p.Client.FullName.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToList();
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<Policy>> ListByClientAsync(int clientId, CancellationToken ct = default)
    {
        IReadOnlyList<Policy> result = db.Policies.Where(p => p.ClientId == clientId).ToList();
        return Task.FromResult(result);
    }

    public void Add(Policy policy) => db.Insert(db.Policies, policy);
}

public sealed class InMemoryClaimRepository(InMemoryDatabase db) : IClaimRepository
{
    public Task<Claim?> GetByIdAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(db.Claims.FirstOrDefault(c => c.Id == id));

    public Task<IReadOnlyList<Claim>> ListAsync(ClaimStatus? status, int? policyId, CancellationToken ct = default)
    {
        IReadOnlyList<Claim> result = db.Claims
            .Where(c => status is null || c.Status == status)
            .Where(c => policyId is null || c.Policy.Id == policyId)
            .OrderByDescending(c => c.SubmittedAtUtc)
            .ToList();
        return Task.FromResult(result);
    }

    public Task<int> CountSettledClaimsForClientSinceAsync(int clientId, DateOnly since, CancellationToken ct = default) =>
        Task.FromResult(db.Claims.Count(c =>
            c.Policy.Client.Id == clientId &&
            c.IncidentDate >= since &&
            c.Status is ClaimStatus.Approved or ClaimStatus.Paid));

    public void Add(Claim claim) => db.Insert(db.Claims, claim);
}

public sealed class InMemorySupportTicketRepository(InMemoryDatabase db) : ISupportTicketRepository
{
    public Task<SupportTicket?> GetByIdAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(db.Tickets.FirstOrDefault(t => t.Id == id));

    public Task<IReadOnlyList<SupportTicket>> ListAsync(TicketStatus? status, CancellationToken ct = default)
    {
        IReadOnlyList<SupportTicket> result = db.Tickets
            .Where(t => status is null || t.Status == status)
            .OrderBy(t => t.DueAtUtc)
            .ToList();
        return Task.FromResult(result);
    }

    public void Add(SupportTicket ticket) => db.Insert(db.Tickets, ticket);
}

public sealed class InMemoryReportQueries(InMemoryDatabase db) : IReportQueries
{
    public Task<IReadOnlyList<ClaimsByStatusRow>> ClaimsByStatusAsync(CancellationToken ct = default)
    {
        IReadOnlyList<ClaimsByStatusRow> rows = db.Claims
            .GroupBy(c => c.Status)
            .Select(g => new ClaimsByStatusRow(g.Key, g.Count(), g.Sum(c => c.AmountClaimed)))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<IReadOnlyList<ProductAmountRow>> PremiumsCollectedByProductAsync(CancellationToken ct = default)
    {
        IReadOnlyList<ProductAmountRow> rows = db.Policies
            .GroupBy(p => p.ProductType)
            .Select(g => new ProductAmountRow(g.Key, g.SelectMany(p => p.Payments).Sum(p => p.Amount)))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<IReadOnlyList<ProductAmountRow>> ClaimsPaidByProductAsync(CancellationToken ct = default)
    {
        IReadOnlyList<ProductAmountRow> rows = db.Claims
            .Where(c => c.Status == ClaimStatus.Paid)
            .GroupBy(c => c.Policy.ProductType)
            .Select(g => new ProductAmountRow(g.Key, g.Sum(c => c.AmountApproved ?? 0m)))
            .ToList();
        return Task.FromResult(rows);
    }

    public Task<DashboardCounts> CountsAsync(DateTime nowUtc, CancellationToken ct = default) =>
        Task.FromResult(new DashboardCounts(
            db.Policies.Count(p => p.Status == PolicyStatus.Active),
            db.Claims.Count(c => c.Status is not (ClaimStatus.Rejected or ClaimStatus.Paid)),
            db.Tickets.Count(t => t.Status != TicketStatus.Resolved),
            db.Tickets.Count(t => t.Status != TicketStatus.Resolved && t.DueAtUtc < nowUtc)));
}
