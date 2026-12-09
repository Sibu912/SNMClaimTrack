using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Rules;

namespace SNMClaimTrack.Application.Dtos;

public static class Mappings
{
    public static ClientDto ToDto(this Client c, DateOnly today) => new(
        c.Id, c.FirstName, c.LastName, c.FullName, c.Email, c.Phone,
        c.DateOfBirth, c.AgeOn(today), c.Suburb, c.CreatedAtUtc);

    public static QuoteResponse ToDto(this QuoteResult q) => new(
        q.IsDeclined, q.DeclineReason, q.BaseMonthlyPremium,
        q.Factors.Select(f => new RatingFactorDto(f.Name, f.Multiplier)).ToList(),
        q.MonthlyPremium, q.AnnualPremium);

    public static PolicySummaryDto ToSummaryDto(this Policy p) => new(
        p.Id, p.PolicyNumber, p.ClientId, p.Client.FullName, p.ProductType, p.RiskArea,
        p.SumInsured, p.MonthlyPremium, p.StartDate, p.EndDate, p.Status);

    public static PolicyDetailDto ToDetailDto(this Policy p, IEnumerable<Claim> claims) => new(
        p.ToSummaryDto(),
        p.Payments.OrderByDescending(x => x.PeriodMonth)
            .Select(x => new PaymentDto(x.Id, x.Amount, x.PeriodMonth, x.PaidAtUtc)).ToList(),
        p.Payments.Sum(x => x.Amount),
        claims.OrderByDescending(c => c.SubmittedAtUtc).Select(c => c.ToSummaryDto()).ToList(),
        p.CreatedAtUtc,
        p.CancelledAtUtc);

    public static ClaimSummaryDto ToSummaryDto(this Claim c) => new(
        c.Id, c.ClaimNumber, c.PolicyId, c.Policy.PolicyNumber, c.Policy.Client.FullName, c.Policy.ProductType,
        c.IncidentDate, c.AmountClaimed, c.AmountApproved, c.Status, c.SubmittedAtUtc, c.LastUpdatedAtUtc);

    public static ClaimDetailDto ToDetailDto(this Claim c) => new(
        c.ToSummaryDto(), c.Description, c.Policy.SumInsured, c.PaidAtUtc, c.Version,
        c.AllowedNextStatuses(),
        c.History.OrderBy(h => h.ChangedAtUtc).ThenBy(h => h.Id)
            .Select(h => new ClaimHistoryDto(h.FromStatus, h.ToStatus, h.ChangedBy, h.Note, h.ChangedAtUtc))
            .ToList());

    public static TicketDto ToDto(this SupportTicket t, DateTime nowUtc)
    {
        var remaining = t.TimeRemaining(nowUtc);
        return new TicketDto(
            t.Id, t.TicketNumber, t.Subject, t.Description, t.Priority, t.Status,
            t.ClientId, t.Client?.FullName, t.CreatedAtUtc, t.DueAtUtc, t.ResolvedAtUtc, t.ResolutionNotes,
            t.IsBreached(nowUtc),
            remaining is null ? null : (int)Math.Floor(remaining.Value.TotalMinutes));
    }
}

/// <summary>Generates human-readable references like CLM-261209-4F7A2C.</summary>
public static class ReferenceNumbers
{
    public static string Create(string prefix, DateTime nowUtc)
    {
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));
        return $"{prefix}-{nowUtc:yyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
    }
}

/// <summary>Loss ratio = claims paid ÷ premiums collected (simplified: cash basis, not earned/incurred).</summary>
public static class LossRatio
{
    public static decimal? Calculate(decimal claimsPaid, decimal premiumsCollected) =>
        premiumsCollected <= 0 ? null : Math.Round(claimsPaid / premiumsCollected, 4, MidpointRounding.AwayFromZero);
}
