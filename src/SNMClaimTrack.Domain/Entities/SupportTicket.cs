using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Domain.Rules;

namespace SNMClaimTrack.Domain.Entities;

/// <summary>A client support request with an SLA deadline based on its priority.</summary>
public class SupportTicket
{
    public const int TicketNumberMaxLength = 30;
    public const int SubjectMaxLength = 150;
    public const int DescriptionMaxLength = 2000;
    public const int ResolutionMaxLength = 1000;

    public int Id { get; private set; }
    public string TicketNumber { get; private set; } = string.Empty;
    public int? ClientId { get; private set; }
    public Client? Client { get; private set; }
    public string Subject { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public TicketPriority Priority { get; private set; }
    public TicketStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    /// <summary>Stored (not calculated on the fly) so SQL reports can filter on it directly.</summary>
    public DateTime DueAtUtc { get; private set; }

    public DateTime? ResolvedAtUtc { get; private set; }
    public string? ResolutionNotes { get; private set; }

    private SupportTicket() { } // for EF Core

    public static SupportTicket Open(
        string ticketNumber, string subject, string description,
        TicketPriority priority, Client? client, DateTime nowUtc)
    {
        if (!Enum.IsDefined(priority))
            throw new DomainException($"Unknown priority '{priority}'.");

        return new SupportTicket
        {
            TicketNumber = Guard.Required(ticketNumber, "Ticket number", TicketNumberMaxLength),
            Subject = Guard.Required(subject, "Subject", SubjectMaxLength),
            Description = Guard.Required(description, "Description", DescriptionMaxLength),
            Priority = priority,
            Client = client,
            ClientId = client?.Id,
            Status = TicketStatus.Open,
            CreatedAtUtc = nowUtc,
            DueAtUtc = SlaPolicy.DueAtUtc(nowUtc, priority) // also rejects non-UTC times
        };
    }

    public void StartWork()
    {
        if (Status != TicketStatus.Open)
            throw new DomainException($"Ticket {TicketNumber} is {Status}; only Open tickets can be started.");
        Status = TicketStatus.InProgress;
    }

    public void Resolve(string resolutionNotes, DateTime nowUtc)
    {
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));
        if (Status == TicketStatus.Resolved)
            throw new DomainException($"Ticket {TicketNumber} is already resolved.");

        ResolutionNotes = Guard.Required(resolutionNotes, "Resolution notes", ResolutionMaxLength);
        ResolvedAtUtc = nowUtc;
        Status = TicketStatus.Resolved;
    }

    /// <summary>
    /// Open tickets breach when the clock passes the due time; resolved tickets breached if they
    /// were resolved late. <paramref name="nowUtc"/> must be UTC (enforced).
    /// </summary>
    public bool IsBreached(DateTime nowUtc)
    {
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));
        return Status == TicketStatus.Resolved
            ? ResolvedAtUtc > DueAtUtc
            : nowUtc > DueAtUtc;
    }

    /// <summary>Time left before the SLA breaches (negative when overdue). Null once resolved.</summary>
    public TimeSpan? TimeRemaining(DateTime nowUtc)
    {
        SlaPolicy.EnsureUtc(nowUtc, nameof(nowUtc));
        return Status == TicketStatus.Resolved ? null : DueAtUtc - nowUtc;
    }
}
