using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Tests.Fakes;

namespace SNMClaimTrack.Tests.Services;

public class PolicyServiceTests
{
    private readonly TestWorld _world = new();

    private CreatePolicyRequest Request(int clientId, int startInDays = 1) => new()
    {
        ClientId = clientId,
        Product = ProductType.Motor,
        Area = RiskArea.Medium,
        SumInsured = 250_000m,
        StartDate = _world.Today.AddDays(startInDays)
    };

    [Fact]
    public async Task New_policy_is_priced_from_the_clients_real_claims_history()
    {
        var client = _world.AddClient(age: 35);
        var existing = _world.AddPolicy(client);
        _world.AddClaim(existing, ClaimStatus.Paid);
        _world.AddClaim(existing, ClaimStatus.Approved);
        _world.AddClaim(existing, ClaimStatus.Rejected); // rejected claims do not count

        var result = await _world.PolicyService().CreateAsync(Request(client.Id));

        // R1,000 base × 1.00 (age 35) × 1.00 (Medium) × 1.30 (2 settled claims)
        Assert.Equal(1_300.00m, result.Policy.MonthlyPremium);
        Assert.Equal(PolicyStatus.Active, result.Policy.Status);
        Assert.StartsWith("POL-", result.Policy.PolicyNumber);
        Assert.Equal(1, _world.Db.SaveCount);
    }

    [Fact]
    public async Task Client_with_too_many_claims_is_declined_and_nothing_is_saved()
    {
        var client = _world.AddClient();
        var existing = _world.AddPolicy(client);
        for (var i = 0; i < 4; i++) _world.AddClaim(existing, ClaimStatus.Paid, amount: 1_000m);
        var policiesBefore = _world.Db.Policies.Count;

        var ex = await Assert.ThrowsAsync<DomainException>(() => _world.PolicyService().CreateAsync(Request(client.Id)));

        Assert.Contains("Declined", ex.Message);
        Assert.Equal(policiesBefore, _world.Db.Policies.Count);
        Assert.Equal(0, _world.Db.SaveCount);
    }

    [Fact]
    public async Task Start_date_in_the_past_is_rejected()
    {
        var client = _world.AddClient();
        await Assert.ThrowsAsync<DomainException>(() => _world.PolicyService().CreateAsync(Request(client.Id, startInDays: -1)));
    }

    [Fact]
    public async Task Unknown_client_gives_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _world.PolicyService().CreateAsync(Request(clientId: 999)));
    }

    [Fact]
    public async Task Recording_a_payment_updates_the_total_paid()
    {
        var policy = _world.AddPolicy(_world.AddClient());
        var service = _world.PolicyService();

        await service.RecordPaymentAsync(policy.Id, new RecordPaymentRequest { Amount = 900m, PeriodMonth = new DateOnly(2026, 11, 1) });
        var detail = await service.RecordPaymentAsync(policy.Id, new RecordPaymentRequest { Amount = 900m, PeriodMonth = new DateOnly(2026, 12, 1) });

        Assert.Equal(1_800m, detail.TotalPremiumsPaid);
        Assert.Equal(2, detail.Payments.Count);
        Assert.Equal(new DateOnly(2026, 12, 1), detail.Payments[0].PeriodMonth); // newest first
    }

    [Fact]
    public void Quote_endpoint_returns_breakdown_without_saving()
    {
        var quote = _world.PolicyService().Quote(new QuoteRequest
        {
            Product = ProductType.Motor, SumInsured = 250_000m, ClientAge = 35, Area = RiskArea.Medium, PriorClaimsLast3Years = 0
        });

        Assert.Equal(900m, quote.MonthlyPremium);
        Assert.Equal(3, quote.Factors.Count);
        Assert.Equal(0, _world.Db.SaveCount);
    }
}
