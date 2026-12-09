using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Domain.Rules;
using SNMClaimTrack.Tests.Fakes;

namespace SNMClaimTrack.Tests.Domain;

public class ClaimTests
{
    private readonly TestWorld _world = new();
    private readonly Policy _policy;

    public ClaimTests()
    {
        _policy = _world.AddPolicy(_world.AddClient(), sumInsured: 250_000m, monthsAgo: 6);
    }

    private Claim Submit(decimal amount = 10_000m, int incidentDaysAgo = 5) =>
        Claim.Submit(_policy, "CLM-1", _world.Today.AddDays(-incidentDaysAgo), "Accident", amount, "agent", _world.Now);

    [Fact]
    public void New_claim_starts_as_submitted_with_one_history_entry()
    {
        var claim = Submit();

        Assert.Equal(ClaimStatus.Submitted, claim.Status);
        var entry = Assert.Single(claim.History);
        Assert.Null(entry.FromStatus);
        Assert.Equal(ClaimStatus.Submitted, entry.ToStatus);
        Assert.NotEqual(Guid.Empty, claim.Version);
    }

    [Fact]
    public void Happy_path_to_paid_records_every_step_and_changes_version_each_time()
    {
        var claim = Submit(amount: 12_000m);
        var versions = new HashSet<Guid> { claim.Version };

        claim.TransitionTo(ClaimStatus.UnderAssessment, "assessor", null, null, _world.Now);
        versions.Add(claim.Version);
        claim.TransitionTo(ClaimStatus.Approved, "manager", "Excess deducted", 11_000m, _world.Now);
        versions.Add(claim.Version);
        claim.TransitionTo(ClaimStatus.Paid, "finance", null, null, _world.Now);
        versions.Add(claim.Version);

        Assert.Equal(ClaimStatus.Paid, claim.Status);
        Assert.Equal(11_000m, claim.AmountApproved);
        Assert.NotNull(claim.PaidAtUtc);
        Assert.Equal(4, claim.History.Count);
        Assert.Equal(4, versions.Count);
        Assert.Empty(claim.AllowedNextStatuses());
    }

    [Fact]
    public void Cannot_skip_straight_from_submitted_to_paid()
    {
        var claim = Submit();

        var ex = Assert.Throws<DomainException>(() =>
            claim.TransitionTo(ClaimStatus.Paid, "finance", null, null, _world.Now));
        Assert.Contains("Cannot move", ex.Message);
        Assert.Equal(ClaimStatus.Submitted, claim.Status);
        Assert.Single(claim.History);
    }

    [Fact]
    public void Approving_requires_an_amount_not_above_the_claim()
    {
        var claim = Submit(amount: 10_000m);
        claim.TransitionTo(ClaimStatus.UnderAssessment, "assessor", null, null, _world.Now);

        Assert.Throws<DomainException>(() => claim.TransitionTo(ClaimStatus.Approved, "manager", null, null, _world.Now));
        Assert.Throws<DomainException>(() => claim.TransitionTo(ClaimStatus.Approved, "manager", null, 10_000.01m, _world.Now));
        Assert.Throws<DomainException>(() => claim.TransitionTo(ClaimStatus.Approved, "manager", null, 0m, _world.Now));
        Assert.Equal(ClaimStatus.UnderAssessment, claim.Status);
    }

    [Fact]
    public void Rejecting_requires_a_reason()
    {
        var claim = Submit();

        Assert.Throws<DomainException>(() => claim.TransitionTo(ClaimStatus.Rejected, "manager", "  ", null, _world.Now));

        claim.TransitionTo(ClaimStatus.Rejected, "manager", "Not covered", null, _world.Now);
        Assert.Equal(ClaimStatus.Rejected, claim.Status);
    }

    [Fact]
    public void Incident_in_the_future_is_rejected()
    {
        Assert.Throws<DomainException>(() => Submit(incidentDaysAgo: -1));
    }

    [Fact]
    public void Incident_before_cover_started_is_rejected()
    {
        var ex = Assert.Throws<DomainException>(() => Submit(incidentDaysAgo: 400));
        Assert.Contains("not in force", ex.Message);
    }

    [Fact]
    public void Claim_above_sum_insured_is_rejected()
    {
        Assert.Throws<DomainException>(() => Submit(amount: 250_000.01m));
    }

    [Fact]
    public void Cancelled_policy_cannot_be_claimed_on()
    {
        _policy.Cancel(_world.Now);
        Assert.Throws<DomainException>(() => Submit());
    }

    [Theory]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.UnderAssessment, true)]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.Rejected, true)]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.Approved, false)]
    [InlineData(ClaimStatus.UnderAssessment, ClaimStatus.Approved, true)]
    [InlineData(ClaimStatus.UnderAssessment, ClaimStatus.Paid, false)]
    [InlineData(ClaimStatus.Approved, ClaimStatus.Paid, true)]
    [InlineData(ClaimStatus.Approved, ClaimStatus.Rejected, false)]
    [InlineData(ClaimStatus.Rejected, ClaimStatus.UnderAssessment, false)]
    [InlineData(ClaimStatus.Paid, ClaimStatus.Approved, false)]
    public void Workflow_table_allows_only_valid_moves(ClaimStatus from, ClaimStatus to, bool expected)
    {
        Assert.Equal(expected, ClaimWorkflow.CanTransition(from, to));
    }
}
