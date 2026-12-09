using Microsoft.Extensions.Logging;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;

namespace SNMClaimTrack.Application.Services;

public sealed class ClaimService(
    IPolicyRepository policies,
    IClaimRepository claims,
    IUnitOfWork unitOfWork,
    TimeProvider time,
    ILogger<ClaimService> logger)
{
    private DateTime NowUtc => time.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<ClaimSummaryDto>> ListAsync(
        ClaimStatus? status, int? policyId, CancellationToken ct = default)
    {
        var results = await claims.ListAsync(status, policyId, ct);
        return results.Select(c => c.ToSummaryDto()).ToList();
    }

    public async Task<ClaimDetailDto> GetAsync(int id, CancellationToken ct = default)
    {
        var claim = await claims.GetByIdAsync(id, ct) ?? throw new NotFoundException("Claim", id);
        return claim.ToDetailDto();
    }

    public async Task<ClaimDetailDto> SubmitAsync(SubmitClaimRequest request, CancellationToken ct = default)
    {
        var policy = await policies.GetByIdAsync(request.PolicyId, ct)
                     ?? throw new NotFoundException("Policy", request.PolicyId);

        var claim = Claim.Submit(
            policy, ReferenceNumbers.Create("CLM", NowUtc), request.IncidentDate,
            request.Description, request.AmountClaimed, request.SubmittedBy, NowUtc);

        claims.Add(claim);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation("Claim {ClaimNumber} submitted on {PolicyNumber} for {Amount}",
            claim.ClaimNumber, policy.PolicyNumber, claim.AmountClaimed);

        return claim.ToDetailDto();
    }

    /// <summary>
    /// Moves a claim through the workflow. Two layers of protection against lost updates:
    /// 1) the caller must send the Version they loaded (catches stale screens);
    /// 2) EF Core's concurrency token catches two saves racing each other.
    /// </summary>
    public async Task<ClaimDetailDto> TransitionAsync(int id, TransitionClaimRequest request, CancellationToken ct = default)
    {
        var claim = await claims.GetByIdAsync(id, ct) ?? throw new NotFoundException("Claim", id);

        if (claim.Version != request.Version)
            throw new ConcurrencyConflictException(
                $"Claim {claim.ClaimNumber} was changed by someone else (it is now {claim.Status}). Reload it and try again.");

        var from = claim.Status;
        claim.TransitionTo(request.ToStatus, request.ChangedBy, request.Note, request.ApprovedAmount, NowUtc);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation("Claim {ClaimNumber} moved {From} -> {To} by {User}",
            claim.ClaimNumber, from, claim.Status, request.ChangedBy);

        return claim.ToDetailDto();
    }
}
