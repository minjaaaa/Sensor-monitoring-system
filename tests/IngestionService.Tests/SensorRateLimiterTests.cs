using IngestionService.Ingestion;

namespace IngestionService.Tests;

public class SensorRateLimiterTests
{
    private static readonly DateTime T0 = new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
    private readonly SensorRateLimiter _limiter = new(TestHelpers.Config());

    [Fact]
    public void TenMessagesInOneSecond_AreAllowed_EleventhIsNot()
    {
        for (var i = 0; i < 10; i++)
            Assert.False(_limiter.RegisterAndCheck("S1", T0.AddMilliseconds(i * 50)));

        Assert.True(_limiter.RegisterAndCheck("S1", T0.AddMilliseconds(600)));
    }

    [Fact]
    public void MessagesOlderThanOneSecond_LeaveTheWindow()
    {
        for (var i = 0; i < 10; i++)
            _limiter.RegisterAndCheck("S1", T0.AddMilliseconds(i * 50));

        Assert.False(_limiter.RegisterAndCheck("S1", T0.AddMilliseconds(1500)));
    }

    [Fact]
    public void SensorsAreCountedSeparately()
    {
        for (var i = 0; i < 10; i++)
            _limiter.RegisterAndCheck("S1", T0);

        Assert.False(_limiter.RegisterAndCheck("S2", T0));
    }
}