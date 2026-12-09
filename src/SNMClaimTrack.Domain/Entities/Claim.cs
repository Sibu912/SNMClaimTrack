using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Domain.Rules;

namespace SNMClaimTrack.Domain.Entities;

/// <summary>
/// A claim against a policy. Status changes only go through <see cref="TransitionTo"/>,
/// which enforces <see cref="ClaimWorkflow"/> and writes an audit trail entry for every change.
/// </summary>
public class Claim
{
    public const int ClaimNumberMaxLength = 30;
    public const int DescriptionMaxLength = 1000;
    public const int NoteMaxLength = 500;
    public const int ActorMaxLength = 80;

    public int Id { get; private set; }
    public string ClaimNumber { get; private set; } = string.Empty;
    public int PolicyId { get; private set; }
    public Policy Policy { get; private set; } = null!;
    public DateOnly IncidentDate { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public decimal AmountClaimed { get; private set; }
    public decimal? AmountApproved { get; private set; }
    public ClaimStatus Status { get; private set; }
    public DateTime SubmittedAtUtc { get; private set; }
    public DateTime LastUpdatedAtUtc { get; private set; }
    public DateTime? PaidAtUtc { get; private set; }

    /// <summary>
    /// Optimistic concurrency token. Changes on every update; EF Core includes it in the
    /// UPDATE's WHERE clause, so two assessors cannot overwrite each other's decision.
    /// </summary>
    public Guid Version { get; private set; }

    public ICollection<ClaimStatusChange> History { get; private set; } = new List<ClaimStatusChange>();

    private Claim() { } // for EF Core

    public static Claim Submit(
        Policy policy, string claimNumber, DateOnly incidentDate, string description,
        decimal amountClaimed, string submittedBy, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(policy);
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));

        var today = DateOnly.FromDateTime(nowUtc);
        if (incidentDate > today)
            throw new DomainException("Incident date cannot be in the future.");

        if (!policy.IsInForceOn(incidentDate))
            throw new DomainException(
                $"Policy {policy.PolicyNumber} was not in force on {incidentDate:yyyy-MM-dd} " +
                $"(status {policy.Status}, cover {policy.StartDate:yyyy-MM-dd} to {policy.EndDate:yyyy-MM-dd}).");

        Guard.Positive(amountClaimed, "Amount claimed");
        if (amountClaimed > policy.SumInsured)
            throw new DomainException(
                $"Amount claimed (R{amountClaimed:N2}) exceeds the sum insured (R{policy.SumInsured:N2}).");

        var claim = new Claim
        {
            Policy = policy,
            PolicyId = policy.Id,
            ClaimNumber = Guard.Required(claimNumber, "Claim number", ClaimNumberMaxLength),
            IncidentDate = incidentDate,
            Description = Guard.Required(description, "Description", DescriptionMaxLength),
            AmountClaimed = amountClaimed,
            Status = ClaimStatus.Submitted,
            SubmittedAtUtc = nowUtc,
            LastUpdatedAtUtc = nowUtc,
            Version = Guid.NewGuid()
        };

        claim.History.Add(new ClaimStatusChange(
            claim, null, ClaimStatus.Submitted,
            Guard.Required(submittedBy, "Submitted by", ActorMaxLength), "Claim submitted", nowUtc));

        return claim;
    }

    /// <summary>Moves the claim to a new status if the workflow and business rules allow it.</summary>
    public void TransitionTo(
        ClaimStatus newStatus, string changedBy, string? note, decimal? approvedAmount, DateTime nowUtc)
    {
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));

        if (!ClaimWorkflow.CanTransition(Status, newStatus))
        {
            var allowed = ClaimWorkflow.NextStatuses(Status);
            var options = allowed.Count == 0 ? "none (final status)" : string.Join(", ", allowed);
            throw new DomainException($"Cannot move claim {ClaimNumber} from {Status} to {newStatus}. Allowed: {options}.");
        }

        var actor = Guard.Required(changedBy, "Changed by", ActorMaxLength);
        var cleanNote = Guard.Optional(note, "Note", NoteMaxLength);

        switch (newStatus)
        {
            case ClaimStatus.Approved:
                if (approvedAmount is null)
                    throw new DomainException("An approved amount is required to approve a claim.");
                Guard.Positive(approvedAmount.Value, "Approved amount");
                if (approvedAmount.Value > AmountClaimed)
                    throw new DomainException(
                        $"Approved amount (R{approvedAmount:N2}) cannot exceed the amount claimed (R{AmountClaimed:N2}).");
                AmountApproved = approvedAmount.Value;
                break;

            case ClaimStatus.Rejected:
                if (cleanNote is null)
                    throw new DomainException("A reason (note) is required to reject a claim.");
                break;

            case ClaimStatus.Paid:
                PaidAtUtc = nowUtc;
                break;
        }

        History.Add(new ClaimStatusChange(this, Status, newStatus, actor, cleanNote, nowUtc));
        Status = newStatus;
        LastUpdatedAtUtc = nowUtc;
        Version = Guid.NewGuid();
    }

    public IReadOnlyList<ClaimStatus> AllowedNextStatuses() => ClaimWorkflow.NextStatuses(Status);
}
