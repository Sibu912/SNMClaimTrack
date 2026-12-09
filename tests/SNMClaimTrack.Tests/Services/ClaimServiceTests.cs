using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Tests.Fakes;

namespace SNMClaimTrack.Tests.Services;

public class ClaimServiceTests
{
    private readonly TestWorld _world = new();

    [Fact]
    public async Task Submitting_a_claim_returns_its_next_possible_statuses()
    {
        var policy = _world.AddPolicy(_world.AddClient());

        var result = await _world.ClaimService().SubmitAsync(new SubmitClaimRequest
        {
            PolicyId = policy.Id,
            IncidentDate = _world.Today.AddDays(-2),
            Description = "Windscreen cracked",
            AmountClaimed = 6_800m,
            SubmittedBy = "Call centre"
        });

        Assert.Equal(ClaimStatus.Submitted, result.Claim.Status);
        Assert.Equal(new[] { ClaimStatus.UnderAssessment, ClaimStatus.Rejected }, result.AllowedNextStatuses);
        Assert.Single(result.History);
    }

    [Fact]
    public async Task Transition_with_current_version_succeeds()
    {
        var claim = _world.AddClaim(_world.AddPolicy(_world.AddClient()));
        var service = _world.ClaimService();

        var result = await service.TransitionAsync(claim.Id, new TransitionClaimRequest
        {
            ToStatus = ClaimStatus.UnderAssessment, ChangedBy = "assessor", Version = claim.Version
        });

        Assert.Equal(ClaimStatus.UnderAssessment, result.Claim.Status);
        Assert.Equal(2, result.History.Count);
        Assert.NotEqual(Guid.Empty, result.Version);
    }

    [Fact]
    public async Task Stale_version_is_rejected_so_one_assessor_cannot_overwrite_another()
    {
        var claim = _world.AddClaim(_world.AddPolicy(_world.AddClient()), ClaimStatus.UnderAssessment);
        var versionSeenByBoth = claim.Version;
        var service = _world.ClaimService();

        // Assessor A approves first.
        await service.TransitionAsync(claim.Id, new TransitionClaimRequest
        {
            ToStatus = ClaimStatus.Approved, ChangedBy = "Assessor A", ApprovedAmount = 9_000m, Version = versionSeenByBoth
        });

        // Assessor B, still looking at the old screen, tries to reject.
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            service.TransitionAsync(claim.Id, new TransitionClaimRequest
            {
                ToStatus = ClaimStatus.Rejected, ChangedBy = "Assessor B", Note = "Not covered", Version = versionSeenByBoth
            }));

        Assert.Equal(ClaimStatus.Approved, claim.Status);
        Assert.Equal(9_000m, claim.AmountApproved);
    }

    [Fact]
    public async Task Database_level_concurrency_conflict_is_passed_on_to_the_caller()
    {
        var claim = _world.AddClaim(_world.AddPolicy(_world.AddClient()));
        _world.Db.FailNextSaveWithConcurrencyConflict = true;

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
            _world.ClaimService().TransitionAsync(claim.Id, new TransitionClaimRequest
            {
                ToStatus = ClaimStatus.UnderAssessment, ChangedBy = "assessor", Version = claim.Version
            }));
    }

    [Fact]
    public async Task Unknown_claim_gives_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _world.ClaimService().GetAsync(12345));
    }
}
