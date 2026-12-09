using SNMClaimTrack.Domain.Entities;
using SNMClaimTrack.Domain.Exceptions;
using SNMClaimTrack.Tests.Fakes;

namespace SNMClaimTrack.Tests.Domain;

public class PolicyAndClientTests
{
    private readonly TestWorld _world = new();

    [Fact]
    public void Policy_covers_exactly_twelve_months()
    {
        var policy = _world.AddPolicy(_world.AddClient(), monthsAgo: 2);

        Assert.Equal(policy.StartDate.AddYears(1).AddDays(-1), policy.EndDate);
        Assert.True(policy.IsInForceOn(policy.StartDate));
        Assert.True(policy.IsInForceOn(policy.EndDate));
        Assert.False(policy.IsInForceOn(policy.StartDate.AddDays(-1)));
        Assert.False(policy.IsInForceOn(policy.EndDate.AddDays(1)));
    }

    [Fact]
    public void Payment_is_stored_against_the_first_of_the_month()
    {
        var policy = _world.AddPolicy(_world.AddClient());

        var payment = policy.RecordPayment(900m, new DateOnly(2026, 11, 17), _world.Now);

        Assert.Equal(new DateOnly(2026, 11, 1), payment.PeriodMonth);
    }

    [Fact]
    public void Same_month_cannot_be_paid_twice()
    {
        var policy = _world.AddPolicy(_world.AddClient());
        policy.RecordPayment(900m, new DateOnly(2026, 11, 1), _world.Now);

        var ex = Assert.Throws<DomainException>(() => policy.RecordPayment(900m, new DateOnly(2026, 11, 28), _world.Now));
        Assert.Contains("already been recorded", ex.Message);
    }

    [Fact]
    public void Cancelled_policy_cannot_take_payments_or_be_cancelled_again()
    {
        var policy = _world.AddPolicy(_world.AddClient());
        policy.Cancel(_world.Now);

        Assert.Throws<DomainException>(() => policy.RecordPayment(900m, _world.Today, _world.Now));
        Assert.Throws<DomainException>(() => policy.Cancel(_world.Now));
    }

    [Fact]
    public void Age_counts_a_birthday_only_once_it_has_happened()
    {
        var client = Client.Create("Lerato", "Mokoena", "l@example.com", "083", new DateOnly(1990, 12, 10), "Sandton", _world.Now);

        Assert.Equal(35, client.AgeOn(new DateOnly(2026, 12, 9)));
        Assert.Equal(36, client.AgeOn(new DateOnly(2026, 12, 10)));
    }

    [Fact]
    public void Client_must_be_an_adult()
    {
        Assert.Throws<DomainException>(() =>
            Client.Create("Young", "Person", "y@example.com", "082", _world.Today.AddYears(-17), "Soweto", _world.Now));
    }

    [Fact]
    public void Client_email_is_stored_lower_case()
    {
        var client = Client.Create("Thabo", "Nkosi", "Thabo.Nkosi@Example.COM", "082", new DateOnly(2000, 1, 1), "Soweto", _world.Now);
        Assert.Equal("thabo.nkosi@example.com", client.Email);
    }
}
