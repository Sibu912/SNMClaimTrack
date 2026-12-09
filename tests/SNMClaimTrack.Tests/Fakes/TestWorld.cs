using Microsoft.Extensions.Logging.Abstractions;
using SNMClaimTrack.Application.DemoData;
using SNMClaimTrack.Application.Services;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Tests.Fakes;

/// <summary>Wires the real services to in-memory repositories and a fake clock.</summary>
public sealed class TestWorld
{
    public FakeTimeProvider Clock { get; } = FakeTimeProvider.Default();
    public InMemoryDatabase Db { get; } = new();

    public InMemoryClientRepository ClientRepo { get; }
    public InMemoryPolicyRepository PolicyRepo { get; }
    public InMemoryClaimRepository ClaimRepo { get; }
    public InMemorySupportTicketRepository TicketRepo { get; }
    public InMemoryUnitOfWork UnitOfWork { get; }

    public TestWorld()
    {
        ClientRepo = new InMemoryClientRepository(Db);
        PolicyRepo = new InMemoryPolicyRepository(Db);
        ClaimRepo = new InMemoryClaimRepository(Db);
        TicketRepo = new InMemorySupportTicketRepository(Db);
        UnitOfWork = new InMemoryUnitOfWork(Db);
    }

    public DateTime Now => Clock.UtcDateTime;
    public DateOnly Today => DateOnly.FromDateTime(Now);

    public ClientService ClientService() =>
        new(ClientRepo, UnitOfWork, Clock, NullLogger<ClientService>.Instance);

    public PolicyService PolicyService() =>
        new(ClientRepo, PolicyRepo, ClaimRepo, UnitOfWork, Clock, NullLogger<PolicyService>.Instance);

    public ClaimService ClaimService() =>
        new(PolicyRepo, ClaimRepo, UnitOfWork, Clock, NullLogger<ClaimService>.Instance);

    public TicketService TicketService() =>
        new(ClientRepo, TicketRepo, UnitOfWork, Clock, NullLogger<TicketService>.Instance);

    public ReportService ReportService() => new(new InMemoryReportQueries(Db), Clock);

    public DemoDataSeeder Seeder() =>
        new(ClientRepo, PolicyRepo, ClaimRepo, TicketRepo, UnitOfWork, Clock, NullLogger<DemoDataSeeder>.Instance);

    // ---- Builders for arranging test data -------------------------------------------------

    public Client AddClient(string email = "test.client@example.com", int age = 35)
    {
        var dob = Today.AddYears(-age).AddDays(-10);
        var client = Client.Create("Test", "Client", email, "082 000 0000", dob, "Bryanston", Now.AddYears(-2));
        ClientRepo.Add(client);
        return client;
    }

    public Policy AddPolicy(Client client, ProductType product = ProductType.Motor, decimal sumInsured = 250_000m, int monthsAgo = 6)
    {
        var start = Today.AddMonths(-monthsAgo);
        var policy = Policy.Create(client, $"POL-T{Db.Policies.Count + 1:000}", product, RiskArea.Medium,
            sumInsured, 900m, start, Now.AddMonths(-monthsAgo));
        PolicyRepo.Add(policy);
        return policy;
    }

    public Claim AddClaim(Policy policy, ClaimStatus finalStatus = ClaimStatus.Submitted, decimal amount = 10_000m, int daysAgo = 30)
    {
        var claim = Claim.Submit(policy, $"CLM-T{Db.Claims.Count + 1:000}", Today.AddDays(-daysAgo),
            "Test claim", amount, "tester", Now.AddDays(-daysAgo + 1));
        ClaimRepo.Add(claim);

        var at = Now.AddDays(-daysAgo + 2);
        if (finalStatus is ClaimStatus.UnderAssessment or ClaimStatus.Approved or ClaimStatus.Paid)
            claim.TransitionTo(ClaimStatus.UnderAssessment, "assessor", null, null, at);
        if (finalStatus is ClaimStatus.Approved or ClaimStatus.Paid)
            claim.TransitionTo(ClaimStatus.Approved, "manager", null, amount, at.AddHours(1));
        if (finalStatus is ClaimStatus.Paid)
            claim.TransitionTo(ClaimStatus.Paid, "finance", null, null, at.AddHours(2));

        return claim;
    }
}
