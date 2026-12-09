using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Domain.Rules;

/// <summary>
/// Resolution targets for support tickets, in calendar hours.
/// All times are UTC. Never compare these with DateTime.Now (see docs/root-cause-analysis/RCA-001).
/// </summary>
public static class SlaPolicy
{
    public static TimeSpan ResolutionTarget(TicketPriority priority) => priority switch
    {
        TicketPriority.Critical => TimeSpan.FromHours(4),
        TicketPriority.High => TimeSpan.FromHours(8),
        TicketPriority.Medium => TimeSpan.FromHours(24),
        TicketPriority.Low => TimeSpan.FromHours(72),
        _ => throw new ArgumentOutOfRangeException(nameof(priority), priority, "Unknown priority")
    };

    public static DateTime DueAtUtc(DateTime createdAtUtc, TicketPriority priority)
    {
        EnsureUtc(createdAtUtc, nameof(createdAtUtc));
        return createdAtUtc + ResolutionTarget(priority);
    }

    /// <summary>Throws if a DateTime is not UTC. Catches local-time bugs early.</summary>
    public static void EnsureUtc(DateTime value, string paramName)
    {
        if (value.Kind != DateTimeKind.Utc)
            throw new ArgumentException($"{paramName} must be a UTC DateTime (Kind was {value.Kind}).", paramName);
    }
}
