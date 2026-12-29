using IngestionService.Alarms;
using IngestionService.Ingestion;
using IngestionService.Security;
using Microsoft.Extensions.Time.Testing;
using Shared.Contracts;
using Shared.Data;

namespace IngestionService.Tests;

public class IngestionHandlerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    private sealed record Setup(IngestionHandler Handler, SensorDbContext Db, FakeTimeProvider Clock, AlarmQueue Alarms)
    {
        public DateTime Now => Clock.GetUtcNow().UtcDateTime;
        public Task<IngestResult> Send(SecureEnvelope env) => Handler.HandleAsync(env, CancellationToken.None);
    }

    private static Setup Create(params Sensor[] sensors)
    {
        var db = TestHelpers.NewDb();
        db.Sensors.AddRange(sensors);
        db.SaveChanges();

        var clock = new FakeTimeProvider(Start);
        var config = TestHelpers.Config();
        var alarms = new AlarmQueue();
        var handler = new IngestionHandler(db, new DevPlainEnvelopeOpener(), config, clock,
            new SensorRateLimiter(config), alarms);
        return new Setup(handler, db, clock, alarms);
    }

    [Fact]
    public async Task ValidMessage_IsAccepted_StoredAndSensorUpdated()
    {
        var s = Create(TestHelpers.ActiveSensor("S1"));

        var r = await s.Send(TestHelpers.Envelope("S1", 1, s.Now, value: 42));

        Assert.Equal(IngestOutcome.Accepted, r.Outcome);
        var m = Assert.Single(s.Db.Measurements);
        Assert.Equal(42, m.Value);
        Assert.Equal(s.Now, m.MeasuredAtUtc);
        Assert.Equal(s.Now, m.ReceivedAtUtc);
        Assert.False(m.IsConsensus);
        var sensor = s.Db.Sensors.Single();
        Assert.Equal(1, sensor.LastMessageId);
        Assert.Equal(s.Now, sensor.LastSeenUtc);
    }

    [Fact]
    public async Task SameMessageIdTwice_IsReplay()
    {
        var s = Create(TestHelpers.ActiveSensor("S1"));
        await s.Send(TestHelpers.Envelope("S1", 5, s.Now));

        var r = await s.Send(TestHelpers.Envelope("S1", 5, s.Now));

        Assert.Equal(IngestOutcome.Replay, r.Outcome);
        Assert.Single(s.Db.Measurements);
    }

    [Fact]
    public async Task OldTimestamp_IsReplay()
    {
        var s = Create(TestHelpers.ActiveSensor("S1"));

        var r = await s.Send(TestHelpers.Envelope("S1", 1, s.Now.AddMinutes(-2)));

        Assert.Equal(IngestOutcome.Replay, r.Outcome);
        Assert.Empty(s.Db.Measurements);
    }

    [Fact]
    public async Task UnknownSensor_IsRejected()
    {
        var s = Create(TestHelpers.ActiveSensor("S1"));

        var r = await s.Send(TestHelpers.Envelope("S9", 1, s.Now));

        Assert.Equal(IngestOutcome.UnknownSensor, r.Outcome);
    }

    [Fact]
    public async Task StandbySensor_IsNotActive()
    {
        var s = Create(new Sensor { Id = "S1", State = SensorState.Standby });

        var r = await s.Send(TestHelpers.Envelope("S1", 1, s.Now));

        Assert.Equal(IngestOutcome.NotActive, r.Outcome);
        Assert.Empty(s.Db.Measurements);
    }

    [Fact]
    public async Task HeaderDifferentFromContent_IsInvalid()
    {
        var s = Create(TestHelpers.ActiveSensor("S1"), TestHelpers.ActiveSensor("S2"));
        var env = TestHelpers.Envelope("S1", 1, s.Now) with { SensorId = "S2" };

        var r = await s.Send(env);

        Assert.Equal(IngestOutcome.Invalid, r.Outcome);
    }

    [Fact]
    public async Task BrokenCiphertext_IsBadSignature()
    {
        var s = Create(TestHelpers.ActiveSensor("S1"));
        var env = TestHelpers.Envelope("S1", 1, s.Now) with { Ciphertext = "ovo-nije-base64!" };

        var r = await s.Send(env);

        Assert.Equal(IngestOutcome.BadSignature, r.Outcome);
    }

    [Fact]
    public async Task MoreThanTenMessagesPerSecond_BlocksSensor()
    {
        var s = Create(TestHelpers.ActiveSensor("S1"));
        for (var id = 1; id <= 10; id++)
            Assert.Equal(IngestOutcome.Accepted, (await s.Send(TestHelpers.Envelope("S1", id, s.Now))).Outcome);

        var eleventh = await s.Send(TestHelpers.Envelope("S1", 11, s.Now));
        var twelfth = await s.Send(TestHelpers.Envelope("S1", 12, s.Now));

        Assert.Equal(IngestOutcome.Blocked, eleventh.Outcome);
        Assert.Equal(IngestOutcome.Blocked, twelfth.Outcome);
        Assert.Equal(s.Now.AddSeconds(60), s.Db.Sensors.Single().BlockedUntilUtc);
        Assert.Equal(10, s.Db.Measurements.Count());
    }

    [Fact]
    public async Task MessageWithAlarm_IsQueuedForNotificationService()
    {
        var s = Create(TestHelpers.ActiveSensor("S1"));

        await s.Send(TestHelpers.Envelope("S1", 1, s.Now, value: 85, alarmPriority: 2));

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await foreach (var alarm in s.Alarms.ReadAllAsync(cts.Token))
        {
            Assert.Equal("S1", alarm.SensorId);
            Assert.Equal(2, alarm.Priority);
            Assert.Equal(85, alarm.Value);
            return;
        }
    }
}