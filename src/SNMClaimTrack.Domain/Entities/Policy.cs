using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Domain.Rules;

namespace SNMClaimTrack.Domain.Entities;

/// <summary>An insurance policy: one product, one client, a 12-month cover period.</summary>
public class Policy
{
    public const int PolicyNumberMaxLength = 30;

    public int Id { get; private set; }
    public string PolicyNumber { get; private set; } = string.Empty;
    public int ClientId { get; private set; }
    public Client Client { get; private set; } = null!;
    public ProductType ProductType { get; private set; }
    public RiskArea RiskArea { get; private set; }
    public decimal SumInsured { get; private set; }
    public decimal MonthlyPremium { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public PolicyStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? CancelledAtUtc { get; private set; }

    public ICollection<PremiumPayment> Payments { get; private set; } = new List<PremiumPayment>();

    private Policy() { } // for EF Core

    public static Policy Create(
        Client client, string policyNumber, ProductType product, RiskArea area,
        decimal sumInsured, decimal monthlyPremium, DateOnly startDate, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(client);
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));

        return new Policy
        {
            Client = client,
            ClientId = client.Id,
            PolicyNumber = Guard.Required(policyNumber, "Policy number", PolicyNumberMaxLength),
            ProductType = product,
            RiskArea = area,
            SumInsured = Guard.Positive(sumInsured, "Sum insured"),
            MonthlyPremium = Guard.Positive(monthlyPremium, "Monthly premium"),
            StartDate = startDate,
            EndDate = startDate.AddYears(1).AddDays(-1),
            Status = PolicyStatus.Active,
            CreatedAtUtc = nowUtc
        };
    }

    /// <summary>True if the policy covered the given date (active and inside the cover period).</summary>
    public bool IsInForceOn(DateOnly date) =>
        Status == PolicyStatus.Active && date >= StartDate && date <= EndDate;

    public PremiumPayment RecordPayment(decimal amount, DateOnly periodMonth, DateTime nowUtc)
    {
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));

        if (Status == PolicyStatus.Cancelled)
            throw new DomainException($"Policy {PolicyNumber} is cancelled and cannot take payments.");

        Guard.Positive(amount, "Payment amount");

        var period = new DateOnly(periodMonth.Year, periodMonth.Month, 1);
        if (Payments.Any(p => p.PeriodMonth == period))
            throw new DomainException($"A premium for {period:MMMM yyyy} has already been recorded on {PolicyNumber}.");

        var payment = new PremiumPayment(this, amount, period, nowUtc);
        Payments.Add(payment);
        return payment;
    }

    public void Cancel(DateTime nowUtc)
    {
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));

        if (Status == PolicyStatus.Cancelled)
            throw new DomainException($"Policy {PolicyNumber} is already cancelled.");

        Status = PolicyStatus.Cancelled;
        CancelledAtUtc = nowUtc;
    }
}
