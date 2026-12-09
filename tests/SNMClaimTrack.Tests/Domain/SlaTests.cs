using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Domain.Rules;
using SNMClaimTrack.Tests.Fakes;

namespace SNMClaimTrack.Tests.Domain;

public class SlaTests
{
    private readonly TestWorld _world = new();

    private SupportTicket Open(TicketPriority priority, double hoursAgo) =>
        SupportTicket.Open("TKT-1", "Subject", "Description", priority, null, _world.Now.AddHours(-hoursAgo));

    [Theory]
    [InlineData(TicketPriority.Critical, 4)]
    [InlineData(TicketPriority.High, 8)]
    [InlineData(TicketPriority.Medium, 24)]
    [InlineData(TicketPriority.Low, 72)]
    public void Due_time_depends_on_priority(TicketPriority priority, int hours)
    {
        var ticket = Open(priority, hoursAgo: 0);
        Assert.Equal(_world.Now.AddHours(hours), ticket.DueAtUtc);
    }

    [Fact]
    public void Open_ticket_breaches_only_after_the_due_time()
    {
        var ticket = Open(TicketPriority.Critical, hoursAgo: 3.5);
        Assert.False(ticket.IsBreached(_world.Now));
        Assert.Equal(30, (int)ticket.TimeRemaining(_world.Now)!.Value.TotalMinutes);

        _world.Clock.Advance(TimeSpan.FromMinutes(31));
        Assert.True(ticket.IsBreached(_world.Now));
        Assert.True(ticket.TimeRemaining(_world.Now) < TimeSpan.Zero);
    }

    [Fact]
    public void Resolved_ticket_is_breached_only_if_it_was_resolved_late()
    {
        var onTime = Open(TicketPriority.High, hoursAgo: 10);
        onTime.Resolve("Fixed", _world.Now.AddHours(-3)); // resolved 7h after opening (SLA 8h)

        var late = Open(TicketPriority.High, hoursAgo: 10);
        late.Resolve("Fixed", _world.Now.AddHours(-1));   // resolved 9h after opening

        Assert.False(onTime.IsBreached(_world.Now));
        Assert.True(late.IsBreached(_world.Now));
        Assert.Null(onTime.TimeRemaining(_world.Now));
    }

    [Fact]
    public void Resolving_twice_is_not_allowed()
    {
        var ticket = Open(TicketPriority.Low, hoursAgo: 1);
        ticket.Resolve("Done", _world.Now);
        Assert.Throws<DomainException>(() => ticket.Resolve("Again", _world.Now));
    }

    // ---- RCA-001 regression tests --------------------------------------------------------
    // Bug: SLA checks compared UTC due times with DateTime.Now (SAST, UTC+2), so tickets were
    // flagged as breached two hours early. See docs/root-cause-analysis/RCA-001-sla-timezone.md.

    [Fact]
    public void RCA001_local_time_is_rejected_instead_of_silently_giving_wrong_answers()
    {
        var ticket = Open(TicketPriority.High, hoursAgo: 1);
        var localNow = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Local);

        Assert.Throws<ArgumentException>(() => ticket.IsBreached(localNow));
        Assert.Throws<ArgumentException>(() => SlaPolicy.DueAtUtc(localNow, TicketPriority.High));
    }

    [Fact]
    public void RCA001_high_ticket_opened_seven_hours_ago_is_not_breached_on_a_UTC_plus_2_server()
    {
        // The clock's local time zone is SAST, exactly like the production servers.
        var ticket = Open(TicketPriority.High, hoursAgo: 7);

        var dto = ticket.ToDto(_world.Now);

        Assert.False(dto.IsBreached);
        Assert.Equal(60, dto.MinutesRemaining);
        Assert.Equal(DateTimeKind.Utc, dto.DueAtUtc.Kind);
    }
}
