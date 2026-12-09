namespace SNMClaimTrack.Tests.Fakes;

/// <summary>A clock the tests control. Its local time zone is SAST (UTC+2) like the real servers.</summary>
public sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private static readonly TimeZoneInfo Sast =
        TimeZoneInfo.CreateCustomTimeZone("SAST", TimeSpan.FromHours(2), "South Africa Standard Time", "SAST");

    public DateTimeOffset UtcNow { get; set; } = utcNow.ToUniversalTime();

    public DateTime UtcDateTime => UtcNow.UtcDateTime;

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public override TimeZoneInfo LocalTimeZone => Sast;

    public void Advance(TimeSpan by) => UtcNow += by;

    /// <summary>9 December 2026, 08:00 UTC (10:00 in Johannesburg).</summary>
    public static FakeTimeProvider Default() => new(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));
}
