using Microsoft.Extensions.Logging;
using SNMClaimTrack.Application.Abstractions;
using SNMClaimTrack.Application.Dtos;
using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Domain.Rules;

namespace SNMClaimTrack.Application.Services;

/// <summary>Underwriting (quotes and new policies), premium collection and cancellations.</summary>
public sealed class PolicyService(
    IClientRepository clients,
    IPolicyRepository policies,
    IClaimRepository claims,
    IUnitOfWork unitOfWork,
    TimeProvider time,
    ILogger<PolicyService> logger)
{
    public const int MaxDaysAheadForStartDate = 90;
    public const int ClaimsHistoryYears = 3;

    private DateTime NowUtc => time.GetUtcNow().UtcDateTime;
    private DateOnly Today => DateOnly.FromDateTime(NowUtc);

    public QuoteResponse Quote(QuoteRequest request) =>
        QuoteCalculator.Calculate(new QuoteInput(
            request.Product, request.SumInsured, request.ClientAge, request.Area, request.PriorClaimsLast3Years))
        .ToDto();

    public async Task<IReadOnlyList<PolicySummaryDto>> ListAsync(
        PolicyStatus? status, string? search, CancellationToken ct = default)
    {
        var results = await policies.ListAsync(status, search, ct);
        return results.Select(p => p.ToSummaryDto()).ToList();
    }

    public async Task<PolicyDetailDto> GetAsync(int id, CancellationToken ct = default)
    {
        var policy = await policies.GetByIdAsync(id, ct) ?? throw new NotFoundException("Policy", id);
        var policyClaims = await claims.ListAsync(status: null, policyId: id, ct);
        return policy.ToDetailDto(policyClaims);
    }

    /// <summary>
    /// Prices the policy from the client's real age and claims history (not from what the user typed),
    /// then issues it. Declined risks are rejected.
    /// </summary>
    public async Task<PolicyDetailDto> CreateAsync(CreatePolicyRequest request, CancellationToken ct = default)
    {
        var client = await clients.GetByIdAsync(request.ClientId, ct)
                     ?? throw new NotFoundException("Client", request.ClientId);

        var today = Today;
        if (request.StartDate < today)
            throw new DomainException("Start date cannot be in the past.");
        if (request.StartDate > today.AddDays(MaxDaysAheadForStartDate))
            throw new DomainException($"Start date must be within {MaxDaysAheadForStartDate} days from today.");

        var priorClaims = await claims.CountSettledClaimsForClientSinceAsync(
            client.Id, today.AddYears(-ClaimsHistoryYears), ct);

        var quote = QuoteCalculator.Calculate(new QuoteInput(
            request.Product, request.SumInsured, client.AgeOn(today), request.Area, priorClaims));

        if (quote.IsDeclined)
            throw new DomainException(quote.DeclineReason ?? "Risk declined.");

        var policy = Policy.Create(
            client, ReferenceNumbers.Create("POL", NowUtc), request.Product, request.Area,
            request.SumInsured, quote.MonthlyPremium, request.StartDate, NowUtc);

        policies.Add(policy);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation(
            "Policy {PolicyNumber} issued to client {ClientId}: {Product}, sum insured {SumInsured}, premium {Premium}/month",
            policy.PolicyNumber, client.Id, policy.ProductType, policy.SumInsured, policy.MonthlyPremium);

        return policy.ToDetailDto([]);
    }

    public async Task<PolicyDetailDto> RecordPaymentAsync(int id, RecordPaymentRequest request, CancellationToken ct = default)
    {
        var policy = await policies.GetByIdAsync(id, ct) ?? throw new NotFoundException("Policy", id);

        var payment = policy.RecordPayment(request.Amount, request.PeriodMonth, NowUtc);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation("Premium of {Amount} for {Period:yyyy-MM} recorded on {PolicyNumber}",
            payment.Amount, payment.PeriodMonth, policy.PolicyNumber);

        return await GetAsync(id, ct);
    }

    public async Task<PolicyDetailDto> CancelAsync(int id, CancellationToken ct = default)
    {
        var policy = await policies.GetByIdAsync(id, ct) ?? throw new NotFoundException("Policy", id);

        policy.Cancel(NowUtc);
        await unitOfWork.SaveChangesAsync(ct);

        logger.LogInformation("Policy {PolicyNumber} cancelled", policy.PolicyNumber);
        return await GetAsync(id, ct);
    }
}
