using System.ComponentModel.DataAnnotations;
using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Application.Dtos;

// Requests use classes with DataAnnotations so [ApiController] returns a 400 with field errors
// before any business code runs. Responses are immutable records.

#region Clients

public sealed class CreateClientRequest
{
    [Required, MaxLength(50)] public string FirstName { get; init; } = string.Empty;
    [Required, MaxLength(50)] public string LastName { get; init; } = string.Empty;
    [Required, EmailAddress, MaxLength(120)] public string Email { get; init; } = string.Empty;
    [Required, MaxLength(20)] public string Phone { get; init; } = string.Empty;
    [Required] public DateOnly DateOfBirth { get; init; }
    [Required, MaxLength(60)] public string Suburb { get; init; } = string.Empty;
}

public sealed record ClientDto(
    int Id, string FirstName, string LastName, string FullName, string Email, string Phone,
    DateOnly DateOfBirth, int Age, string Suburb, DateTime CreatedAtUtc);

#endregion

#region Quotes

public sealed class QuoteRequest
{
    [Required] public ProductType Product { get; init; }
    [Range(1, 100_000_000)] public decimal SumInsured { get; init; }
    [Range(18, 85)] public int ClientAge { get; init; }
    [Required] public RiskArea Area { get; init; }
    [Range(0, 20)] public int PriorClaimsLast3Years { get; init; }
}

public sealed record RatingFactorDto(string Name, decimal Multiplier);

public sealed record QuoteResponse(
    bool IsDeclined, string? DeclineReason, decimal BaseMonthlyPremium,
    IReadOnlyList<RatingFactorDto> Factors, decimal MonthlyPremium, decimal AnnualPremium);

#endregion

#region Policies

public sealed class CreatePolicyRequest
{
    [Range(1, int.MaxValue)] public int ClientId { get; init; }
    [Required] public ProductType Product { get; init; }
    [Required] public RiskArea Area { get; init; }
    [Range(1, 100_000_000)] public decimal SumInsured { get; init; }
    [Required] public DateOnly StartDate { get; init; }
}

public sealed class RecordPaymentRequest
{
    [Range(0.01, 1_000_000)] public decimal Amount { get; init; }

    /// <summary>Any date in the month being paid for; stored as the 1st of that month.</summary>
    [Required] public DateOnly PeriodMonth { get; init; }
}

public sealed record PolicySummaryDto(
    int Id, string PolicyNumber, int ClientId, string ClientName, ProductType Product, RiskArea Area,
    decimal SumInsured, decimal MonthlyPremium, DateOnly StartDate, DateOnly EndDate, PolicyStatus Status);

public sealed record PaymentDto(int Id, decimal Amount, DateOnly PeriodMonth, DateTime PaidAtUtc);

public sealed record PolicyDetailDto(
    PolicySummaryDto Policy, IReadOnlyList<PaymentDto> Payments, decimal TotalPremiumsPaid,
    IReadOnlyList<ClaimSummaryDto> Claims, DateTime CreatedAtUtc, DateTime? CancelledAtUtc);

#endregion

#region Claims

public sealed class SubmitClaimRequest
{
    [Range(1, int.MaxValue)] public int PolicyId { get; init; }
    [Required] public DateOnly IncidentDate { get; init; }
    [Required, MaxLength(1000)] public string Description { get; init; } = string.Empty;
    [Range(0.01, 100_000_000)] public decimal AmountClaimed { get; init; }
    [Required, MaxLength(80)] public string SubmittedBy { get; init; } = string.Empty;
}

public sealed class TransitionClaimRequest
{
    [Required] public ClaimStatus ToStatus { get; init; }
    [Required, MaxLength(80)] public string ChangedBy { get; init; } = string.Empty;
    [MaxLength(500)] public string? Note { get; init; }

    /// <summary>Required when approving.</summary>
    public decimal? ApprovedAmount { get; init; }

    /// <summary>The claim version the user was looking at. A mismatch means someone else changed it (HTTP 409).</summary>
    [Required] public Guid Version { get; init; }
}

public sealed record ClaimSummaryDto(
    int Id, string ClaimNumber, int PolicyId, string PolicyNumber, string ClientName, ProductType Product,
    DateOnly IncidentDate, decimal AmountClaimed, decimal? AmountApproved, ClaimStatus Status,
    DateTime SubmittedAtUtc, DateTime LastUpdatedAtUtc);

public sealed record ClaimHistoryDto(
    ClaimStatus? FromStatus, ClaimStatus ToStatus, string ChangedBy, string? Note, DateTime ChangedAtUtc);

public sealed record ClaimDetailDto(
    ClaimSummaryDto Claim, string Description, decimal SumInsured, DateTime? PaidAtUtc, Guid Version,
    IReadOnlyList<ClaimStatus> AllowedNextStatuses, IReadOnlyList<ClaimHistoryDto> History);

#endregion

#region Support tickets

public sealed class CreateTicketRequest
{
    [Required, MaxLength(150)] public string Subject { get; init; } = string.Empty;
    [Required, MaxLength(2000)] public string Description { get; init; } = string.Empty;
    [Required] public TicketPriority Priority { get; init; }
    public int? ClientId { get; init; }
}

public sealed class ResolveTicketRequest
{
    [Required, MaxLength(1000)] public string ResolutionNotes { get; init; } = string.Empty;
}

public sealed record TicketDto(
    int Id, string TicketNumber, string Subject, string Description, TicketPriority Priority, TicketStatus Status,
    int? ClientId, string? ClientName, DateTime CreatedAtUtc, DateTime DueAtUtc, DateTime? ResolvedAtUtc,
    string? ResolutionNotes, bool IsBreached, int? MinutesRemaining);

#endregion

#region Reports

public sealed record ClaimsByStatusRow(ClaimStatus Status, int Count, decimal TotalClaimed);

public sealed record ProductAmountRow(ProductType Product, decimal Amount);

public sealed record DashboardCounts(int ActivePolicies, int OpenClaims, int OpenTickets, int BreachedOpenTickets);

public sealed record LossRatioRow(ProductType Product, decimal PremiumsCollected, decimal ClaimsPaid, decimal? LossRatio);

public sealed record DashboardDto(
    int ActivePolicies, int OpenClaims, int OpenTickets, int BreachedOpenTickets,
    decimal TotalPremiumsCollected, decimal TotalClaimsPaid, decimal? OverallLossRatio,
    IReadOnlyList<ClaimsByStatusRow> ClaimsByStatus, IReadOnlyList<LossRatioRow> LossRatioByProduct);

#endregion
