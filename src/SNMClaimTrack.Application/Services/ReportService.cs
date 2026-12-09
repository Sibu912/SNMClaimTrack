using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Application.Services;

public sealed class ReportService(IReportQueries reports, TimeProvider time)
{
    public async Task<DashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        var counts = await reports.CountsAsync(time.GetUtcNow().UtcDateTime, ct);
        var byStatus = await reports.ClaimsByStatusAsync(ct);
        var premiums = await reports.PremiumsCollectedByProductAsync(ct);
        var paid = await reports.ClaimsPaidByProductAsync(ct);

        var lossRatios = Enum.GetValues<ProductType>()
            .Select(product =>
            {
                var premium = premiums.Where(p => p.Product == product).Sum(p => p.Amount);
                var claimsPaid = paid.Where(p => p.Product == product).Sum(p => p.Amount);
                return new LossRatioRow(product, premium, claimsPaid, LossRatio.Calculate(claimsPaid, premium));
            })
            .ToList();

        var totalPremiums = lossRatios.Sum(r => r.PremiumsCollected);
        var totalPaid = lossRatios.Sum(r => r.ClaimsPaid);

        // Show every status, including ones with zero claims, in workflow order.
        var statusRows = Enum.GetValues<ClaimStatus>()
            .Select(s => byStatus.FirstOrDefault(r => r.Status == s) ?? new ClaimsByStatusRow(s, 0, 0m))
            .ToList();

        return new DashboardDto(
            counts.ActivePolicies, counts.OpenClaims, counts.OpenTickets, counts.BreachedOpenTickets,
            totalPremiums, totalPaid, LossRatio.Calculate(totalPaid, totalPremiums),
            statusRows, lossRatios);
    }
}
