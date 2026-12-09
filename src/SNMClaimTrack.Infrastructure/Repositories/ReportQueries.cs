using Microsoft.EntityFrameworkCore;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Infrastructure.Persistence;

namespace SNMClaimTrack.Infrastructure.Repositories;

/// <summary>
/// Dashboard aggregates. Each LINQ query becomes a single GROUP BY / COUNT in SQL,
/// so no rows are pulled into memory just to be added up.
/// </summary>
public sealed class ReportQueries(AppDbContext db) : IReportQueries
{
    public async Task<IReadOnlyList<ClaimsByStatusRow>> ClaimsByStatusAsync(CancellationToken ct = default)
    {
        var rows = await db.Claims.AsNoTracking()
            .GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Count = g.Count(), Total = g.Sum(c => c.AmountClaimed) })
            .ToListAsync(ct);

        return rows.Select(r => new ClaimsByStatusRow(r.Status, r.Count, r.Total)).ToList();
    }

    public async Task<IReadOnlyList<ProductAmountRow>> PremiumsCollectedByProductAsync(CancellationToken ct = default)
    {
        var rows = await db.PremiumPayments.AsNoTracking()
            .Join(db.Policies, pay => pay.PolicyId, pol => pol.Id, (pay, pol) => new { pol.ProductType, pay.Amount })
            .GroupBy(x => x.ProductType)
            .Select(g => new { Product = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToListAsync(ct);

        return rows.Select(r => new ProductAmountRow(r.Product, r.Amount)).ToList();
    }

    public async Task<IReadOnlyList<ProductAmountRow>> ClaimsPaidByProductAsync(CancellationToken ct = default)
    {
        var rows = await db.Claims.AsNoTracking()
            .Where(c => c.Status == ClaimStatus.Paid)
            .Join(db.Policies, c => c.PolicyId, pol => pol.Id, (c, pol) => new { pol.ProductType, Amount = c.AmountApproved ?? 0m })
            .GroupBy(x => x.ProductType)
            .Select(g => new { Product = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToListAsync(ct);

        return rows.Select(r => new ProductAmountRow(r.Product, r.Amount)).ToList();
    }

    public async Task<DashboardCounts> CountsAsync(DateTime nowUtc, CancellationToken ct = default)
    {
        // Run one after another: a DbContext does not allow parallel queries.
        var activePolicies = await db.Policies.CountAsync(p => p.Status == PolicyStatus.Active, ct);
        var openClaims = await db.Claims.CountAsync(c => c.Status != ClaimStatus.Rejected && c.Status != ClaimStatus.Paid, ct);
        var openTickets = await db.SupportTickets.CountAsync(t => t.Status != TicketStatus.Resolved, ct);
        var breached = await db.SupportTickets.CountAsync(t => t.Status != TicketStatus.Resolved && t.DueAtUtc < nowUtc, ct);

        return new DashboardCounts(activePolicies, openClaims, openTickets, breached);
    }
}
