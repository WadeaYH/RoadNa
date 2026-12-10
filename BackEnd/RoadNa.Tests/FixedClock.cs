namespace RoadNa.Tests;

/// <summary>A clock a test can set, so due dates and "taken after" rules are exact.</summary>
public sealed class FixedClock(DateTime utcNow) : TimeProvider
{
    private DateTimeOffset now = new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));

    public override DateTimeOffset GetUtcNow() => now;

    public void Advance(TimeSpan time) => now += time;
}
