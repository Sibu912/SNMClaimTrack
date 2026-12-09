using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Domain.Rules;

/// <summary>
/// The single source of truth for which claim status changes are allowed.
/// Keeping it in one table means the API, the UI buttons and the tests all agree.
/// </summary>
public static class ClaimWorkflow
{
    private static readonly IReadOnlyDictionary<ClaimStatus, ClaimStatus[]> Allowed =
        new Dictionary<ClaimStatus, ClaimStatus[]>
        {
            [ClaimStatus.Submitted] = [ClaimStatus.UnderAssessment, ClaimStatus.Rejected],
            [ClaimStatus.UnderAssessment] = [ClaimStatus.Approved, ClaimStatus.Rejected],
            [ClaimStatus.Approved] = [ClaimStatus.Paid],
            [ClaimStatus.Rejected] = [],
            [ClaimStatus.Paid] = []
        };

    public static IReadOnlyList<ClaimStatus> NextStatuses(ClaimStatus current) =>
        Allowed.TryGetValue(current, out var next) ? next : [];

    public static bool CanTransition(ClaimStatus from, ClaimStatus to) =>
        NextStatuses(from).Contains(to);

    public static bool IsFinal(ClaimStatus status) => NextStatuses(status).Count == 0;
}
