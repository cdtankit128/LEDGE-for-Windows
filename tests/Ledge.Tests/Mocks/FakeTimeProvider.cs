namespace Ledge.Tests.Mocks;

using System;

public sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;
    private readonly TimeZoneInfo _timeZone;

    public FakeTimeProvider(DateTime localTime)
    {
        _timeZone = TimeZoneInfo.Local;
        _utcNow = new DateTimeOffset(localTime, _timeZone.GetUtcOffset(localTime)).ToUniversalTime();
    }

    public override DateTimeOffset GetUtcNow() => _utcNow;
    public override TimeZoneInfo LocalTimeZone => _timeZone;

    public void Advance(TimeSpan delta)
    {
        _utcNow = _utcNow.Add(delta);
    }

    public void SetLocalTime(DateTime localTime)
    {
        _utcNow = new DateTimeOffset(localTime, _timeZone.GetUtcOffset(localTime)).ToUniversalTime();
    }
}
