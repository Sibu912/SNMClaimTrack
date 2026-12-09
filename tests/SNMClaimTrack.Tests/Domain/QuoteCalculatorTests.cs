using SNMClaimTrack.Domain.Enums;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Domain.Rules;

namespace SNMClaimTrack.Tests.Domain;

public class QuoteCalculatorTests
{
    [Fact]
    public void Motor_standard_risk_gets_no_claims_discount()
    {
        // R250,000 × 4.8% ÷ 12 = R1,000 base; age 35 ×1.00, Medium ×1.00, no claims ×0.90
        var result = QuoteCalculator.Calculate(new QuoteInput(ProductType.Motor, 250_000m, 35, RiskArea.Medium, 0));

        Assert.False(result.IsDeclined);
        Assert.Equal(1_000.00m, result.BaseMonthlyPremium);
        Assert.Equal(900.00m, result.MonthlyPremium);
        Assert.Equal(10_800.00m, result.AnnualPremium);
        Assert.Equal(3, result.Factors.Count);
    }

    [Fact]
    public void Young_driver_in_high_risk_area_pays_loaded_premium()
    {
        // R180,000 × 4.8% ÷ 12 = R720; × 1.45 (under 25) × 1.30 (High) × 0.90 (no claims) = R1,221.48
        var result = QuoteCalculator.Calculate(new QuoteInput(ProductType.Motor, 180_000m, 23, RiskArea.High, 0));

        Assert.Equal(1_221.48m, result.MonthlyPremium);
        Assert.Contains(result.Factors, f => f.Name == "Driver age under 25" && f.Multiplier == 1.45m);
    }

    [Fact]
    public void Home_is_not_rated_on_age_and_rounds_once_at_the_end()
    {
        // R1,500,000 × 0.45% ÷ 12 = R562.50; × 1.00 × 0.90 (Low) × 0.90 = R455.625 → R455.63
        var result = QuoteCalculator.Calculate(new QuoteInput(ProductType.Home, 1_500_000m, 22, RiskArea.Low, 0));

        Assert.Equal(455.63m, result.MonthlyPremium);
        Assert.Contains(result.Factors, f => f.Name.StartsWith("Age (not rated") && f.Multiplier == 1.00m);
    }

    [Fact]
    public void Minimum_premium_is_applied_to_very_small_risks()
    {
        var result = QuoteCalculator.Calculate(new QuoteInput(ProductType.Motor, 20_000m, 40, RiskArea.Low, 0));

        Assert.Equal(QuoteCalculator.MinimumMonthlyPremium, result.MonthlyPremium);
        Assert.Contains(result.Factors, f => f.Name.StartsWith("Minimum premium"));
    }

    [Theory]
    [InlineData(1, 1.10)]
    [InlineData(2, 1.30)]
    [InlineData(3, 1.60)]
    public void Prior_claims_load_the_premium(int priorClaims, double expectedFactor)
    {
        var result = QuoteCalculator.Calculate(new QuoteInput(ProductType.Motor, 250_000m, 35, RiskArea.Medium, priorClaims));

        Assert.Equal(Math.Round(1_000m * (decimal)expectedFactor, 2), result.MonthlyPremium);
    }

    [Fact]
    public void More_than_three_prior_claims_is_declined()
    {
        var result = QuoteCalculator.Calculate(new QuoteInput(ProductType.Motor, 250_000m, 35, RiskArea.Medium, 4));

        Assert.True(result.IsDeclined);
        Assert.NotNull(result.DeclineReason);
        Assert.Equal(0m, result.MonthlyPremium);
    }

    [Theory]
    [InlineData(ProductType.Motor, 19_999.0)]
    [InlineData(ProductType.Motor, 2_000_001.0)]
    [InlineData(ProductType.Home, 99_999.0)]
    public void Sum_insured_outside_product_limits_is_rejected(ProductType product, double sumInsured)
    {
        Assert.Throws<DomainException>(() =>
            QuoteCalculator.Calculate(new QuoteInput(product, (decimal)sumInsured, 35, RiskArea.Medium, 0)));
    }

    [Theory]
    [InlineData(17)]
    [InlineData(86)]
    public void Age_outside_18_to_85_is_rejected(int age)
    {
        Assert.Throws<DomainException>(() =>
            QuoteCalculator.Calculate(new QuoteInput(ProductType.Motor, 250_000m, age, RiskArea.Medium, 0)));
    }
}
