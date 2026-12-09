using SNMClaimTrack.Domain.Enums;

namespace SNMClaimTrack.Domain.Rules;

/// <summary>Everything the underwriter needs to price a policy.</summary>
public sealed record QuoteInput(
    ProductType Product,
    decimal SumInsured,
    int ClientAge,
    RiskArea Area,
    int PriorClaimsLast3Years);

/// <summary>One line of the premium breakdown, e.g. "Area risk (High) × 1.30".</summary>
public sealed record RatingFactor(string Name, decimal Multiplier);

public sealed record QuoteResult(
    bool IsDeclined,
    string? DeclineReason,
    decimal BaseMonthlyPremium,
    IReadOnlyList<RatingFactor> Factors,
    decimal MonthlyPremium,
    decimal AnnualPremium)
{
    public static QuoteResult Declined(string reason) =>
        new(true, reason, 0m, [], 0m, 0m);
}

/// <summary>
/// Simple underwriting engine. Premium = sum insured × annual base rate ÷ 12 × all rating factors,
/// rounded once at the end (rounding each step causes cent-level drift).
/// The rates are illustrative, not real actuarial figures.
/// </summary>
public static class QuoteCalculator
{
    public const decimal MinimumMonthlyPremium = 150m;
    public const int MaxPriorClaims = 3;

    private static readonly IReadOnlyDictionary<ProductType, decimal> AnnualBaseRate =
        new Dictionary<ProductType, decimal>
        {
            [ProductType.Motor] = 0.048m,  // 4.8% of vehicle value per year
            [ProductType.Home] = 0.0045m   // 0.45% of building value per year
        };

    private static readonly IReadOnlyDictionary<ProductType, (decimal Min, decimal Max)> SumInsuredLimits =
        new Dictionary<ProductType, (decimal, decimal)>
        {
            [ProductType.Motor] = (20_000m, 2_000_000m),
            [ProductType.Home] = (100_000m, 10_000_000m)
        };

    public static QuoteResult Calculate(QuoteInput input)
    {
        Validate(input);

        if (input.PriorClaimsLast3Years > MaxPriorClaims)
            return QuoteResult.Declined(
                $"Declined: {input.PriorClaimsLast3Years} claims in the last 3 years exceeds the limit of {MaxPriorClaims}.");

        var baseMonthly = input.SumInsured * AnnualBaseRate[input.Product] / 12m;

        var factors = new List<RatingFactor>
        {
            AgeFactor(input.Product, input.ClientAge),
            AreaFactor(input.Area),
            ClaimsHistoryFactor(input.PriorClaimsLast3Years)
        };

        var premium = factors.Aggregate(baseMonthly, (total, f) => total * f.Multiplier);
        premium = Math.Round(premium, 2, MidpointRounding.AwayFromZero);

        if (premium < MinimumMonthlyPremium)
        {
            factors.Add(new RatingFactor($"Minimum premium applied (R{MinimumMonthlyPremium:0})", 1m));
            premium = MinimumMonthlyPremium;
        }

        return new QuoteResult(
            IsDeclined: false,
            DeclineReason: null,
            BaseMonthlyPremium: Math.Round(baseMonthly, 2, MidpointRounding.AwayFromZero),
            Factors: factors,
            MonthlyPremium: premium,
            AnnualPremium: premium * 12m);
    }

    private static void Validate(QuoteInput input)
    {
        if (!AnnualBaseRate.ContainsKey(input.Product))
            throw new Exceptions.DomainException($"Unsupported product '{input.Product}'.");

        var (min, max) = SumInsuredLimits[input.Product];
        if (input.SumInsured < min || input.SumInsured > max)
            throw new Exceptions.DomainException(
                $"Sum insured for {input.Product} must be between R{min:N0} and R{max:N0}.");

        if (input.ClientAge is < 18 or > 85)
            throw new Exceptions.DomainException("Client must be between 18 and 85 years old.");

        if (input.PriorClaimsLast3Years < 0)
            throw new Exceptions.DomainException("Prior claims cannot be negative.");

        if (!Enum.IsDefined(input.Area))
            throw new Exceptions.DomainException($"Unknown risk area '{input.Area}'.");
    }

    private static RatingFactor AgeFactor(ProductType product, int age)
    {
        if (product != ProductType.Motor)
            return new RatingFactor("Age (not rated for Home)", 1.00m);

        return age switch
        {
            < 25 => new RatingFactor("Driver age under 25", 1.45m),
            < 30 => new RatingFactor("Driver age 25-29", 1.20m),
            < 60 => new RatingFactor("Driver age 30-59", 1.00m),
            _ => new RatingFactor("Driver age 60+", 1.10m)
        };
    }

    private static RatingFactor AreaFactor(RiskArea area) => area switch
    {
        RiskArea.Low => new RatingFactor("Area risk (Low)", 0.90m),
        RiskArea.Medium => new RatingFactor("Area risk (Medium)", 1.00m),
        RiskArea.High => new RatingFactor("Area risk (High)", 1.30m),
        _ => throw new ArgumentOutOfRangeException(nameof(area))
    };

    private static RatingFactor ClaimsHistoryFactor(int priorClaims) => priorClaims switch
    {
        0 => new RatingFactor("No-claims discount", 0.90m),
        1 => new RatingFactor("1 prior claim", 1.10m),
        2 => new RatingFactor("2 prior claims", 1.30m),
        _ => new RatingFactor("3 prior claims", 1.60m)
    };
}
