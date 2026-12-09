using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Domain.Entities;

/// <summary>Audit trail row: who moved a claim from which status to which, when, and why.</summary>
public class ClaimStatusChange
{
    public int Id { get; private set; }
    public int ClaimId { get; private set; }
    public Claim Claim { get; private set; } = null!;
    public ClaimStatus? FromStatus { get; private set; }
    public ClaimStatus ToStatus { get; private set; }
    public string ChangedBy { get; private set; } = string.Empty;
    public string? Note { get; private set; }
    public DateTime ChangedAtUtc { get; private set; }

    private ClaimStatusChange() { } // for EF Core

    internal ClaimStatusChange(
        Claim claim, ClaimStatus? from, ClaimStatus to, string changedBy, string? note, DateTime changedAtUtc)
    {
        Claim = claim;
        ClaimId = claim.Id;
        FromStatus = from;
        ToStatus = to;
        ChangedBy = changedBy;
        Note = note;
        ChangedAtUtc = changedAtUtc;
    }
}
