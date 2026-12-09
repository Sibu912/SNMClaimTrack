namespace SNMClaimTrack.Domain.Entities;

public class PremiumPayment
{
    public int Id { get; private set; }
    public int PolicyId { get; private set; }
    public Policy Policy { get; private set; } = null!;
    public decimal Amount { get; private set; }

    /// <summary>The month this payment covers, stored as the 1st of that month.</summary>
    public DateOnly PeriodMonth { get; private set; }

    public DateTime PaidAtUtc { get; private set; }

    private PremiumPayment() { } // for EF Core

    internal PremiumPayment(Policy policy, decimal amount, DateOnly periodMonth, DateTime paidAtUtc)
    {
        Policy = policy;
        PolicyId = policy.Id;
        Amount = amount;
        PeriodMonth = periodMonth;
        PaidAtUtc = paidAtUtc;
    }
}
