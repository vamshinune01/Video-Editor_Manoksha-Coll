namespace CollectionMediaProcessor.Tests.TestSupport;

/// <summary>Deterministic clock for testing expiration logic without real waits.</summary>
internal sealed class FakeTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
