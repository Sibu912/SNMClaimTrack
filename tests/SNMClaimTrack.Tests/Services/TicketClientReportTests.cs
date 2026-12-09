using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Tests.Fakes;

namespace SNMClaimTrack.Tests.Services;

public class TicketServiceTests
{
    private readonly TestWorld _world = new();

    [Fact]
    public async Task Breached_only_filter_returns_overdue_tickets()
    {
        var service = _world.TicketService();
        await service.CreateAsync(new CreateTicketRequest { Subject = "Urgent", Description = "x", Priority = TicketPriority.Critical });
        await service.CreateAsync(new CreateTicketRequest { Subject = "Later", Description = "x", Priority = TicketPriority.Low });

        _world.Clock.Advance(TimeSpan.FromHours(5)); // past the 4h Critical SLA, well inside the 72h Low SLA

        var breached = await service.ListAsync(status: null, breachedOnly: true);

        var only = Assert.Single(breached);
        Assert.Equal("Urgent", only.Subject);
        Assert.True(only.MinutesRemaining < 0);
    }

    [Fact]
    public async Task Ticket_for_unknown_client_gives_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _world.TicketService().CreateAsync(
            new CreateTicketRequest { Subject = "s", Description = "d", Priority = TicketPriority.Low, ClientId = 77 }));
    }
}

public class ClientServiceTests
{
    private readonly TestWorld _world = new();

    [Fact]
    public async Task Duplicate_email_is_rejected_regardless_of_case()
    {
        var service = _world.ClientService();
        var request = new CreateClientRequest
        {
            FirstName = "Zanele", LastName = "Mthembu", Email = "zanele@example.com",
            Phone = "081 555 0108", DateOfBirth = new DateOnly(1994, 5, 18), Suburb = "Bryanston"
        };

        await service.CreateAsync(request);
        var duplicate = new CreateClientRequest
        {
            FirstName = "Z", LastName = "M", Email = "ZANELE@example.com",
            Phone = "0", DateOfBirth = new DateOnly(1994, 5, 18), Suburb = "x"
        };

        await Assert.ThrowsAsync<DomainException>(() => service.CreateAsync(duplicate));
    }
}

public class ReportServiceTests
{
    private readonly TestWorld _world = new();

    [Fact]
    public async Task Loss_ratio_is_claims_paid_divided_by_premiums_collected()
    {
        var policy = _world.AddPolicy(_world.AddClient(), ProductType.Motor);
        for (var m = 1; m <= 4; m++) policy.RecordPayment(1_000m, new DateOnly(2026, m, 1), _world.Now);
        _world.AddClaim(policy, ClaimStatus.Paid, amount: 1_000m);
        _world.AddClaim(policy, ClaimStatus.Approved, amount: 5_000m); // approved but not paid: excluded

        var dashboard = await _world.ReportService().GetDashboardAsync();

        var motor = dashboard.LossRatioByProduct.Single(r => r.Product == ProductType.Motor);
        Assert.Equal(4_000m, motor.PremiumsCollected);
        Assert.Equal(1_000m, motor.ClaimsPaid);
        Assert.Equal(0.25m, motor.LossRatio);

        var home = dashboard.LossRatioByProduct.Single(r => r.Product == ProductType.Home);
        Assert.Null(home.LossRatio); // no premiums yet: undefined, not zero
    }

    [Fact]
    public void Loss_ratio_with_zero_premiums_is_null()
    {
        Assert.Null(LossRatio.Calculate(100m, 0m));
        Assert.Equal(1.5m, LossRatio.Calculate(150m, 100m));
    }
}

public class DemoDataSeederTests
{
    [Fact]
    public async Task Seeds_a_consistent_data_set_once()
    {
        var world = new TestWorld();

        Assert.True(await world.Seeder().SeedAsync());
        Assert.False(await world.Seeder().SeedAsync()); // second run does nothing

        Assert.Equal(8, world.Db.Clients.Count);
        Assert.Equal(10, world.Db.Policies.Count);
        Assert.Equal(8, world.Db.Claims.Count);
        Assert.Equal(7, world.Db.Tickets.Count);

        var dashboard = await world.ReportService().GetDashboardAsync();
        Assert.Equal(10, dashboard.ActivePolicies);
        Assert.Equal(4, dashboard.OpenClaims);           // Submitted ×2, UnderAssessment, Approved
        Assert.Equal(4, dashboard.OpenTickets);
        Assert.Equal(2, dashboard.BreachedOpenTickets);  // the Critical and the Medium ticket
        Assert.True(dashboard.OverallLossRatio > 0);
    }
}
