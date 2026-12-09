namespace SNMClaimTrack.Domain.Enums;

public enum ProductType
{
    Motor = 1,
    Home = 2
}

/// <summary>Risk rating of the area where the insured item is kept.</summary>
public enum RiskArea
{
    Low = 1,
    Medium = 2,
    High = 3
}

public enum PolicyStatus
{
    Active = 1,
    Lapsed = 2,
    Cancelled = 3
}

/// <summary>
/// Claim lifecycle: Submitted → UnderAssessment → Approved/Rejected, then Approved → Paid.
/// See <see cref="Rules.ClaimWorkflow"/> for the allowed transitions.
/// </summary>
public enum ClaimStatus
{
    Submitted = 1,
    UnderAssessment = 2,
    Approved = 3,
    Rejected = 4,
    Paid = 5
}

public enum TicketPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum TicketStatus
{
    Open = 1,
    InProgress = 2,
    Resolved = 3
}
