using IngestionService.Monitoring;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Shared.Contracts;
using Shared.Data;

namespace IngestionService.Tests;

public class SensorMonitorTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);

    // Senzor koji se poslednji put javio pre `secondsAgo` sekundi
    private static Sensor S(string id, SensorState state, double secondsAgo) =>
        new() { Id = id, State = state, LastSeenUtc = Start.UtcDateTime.AddSeconds(-secondsAgo) };

    private static (SensorMonitor Monitor, IServiceProvider Services, FakeTimeProvider Clock) Create(params Sensor[] sensors)
    {
        var dbName = Guid.NewGuid().ToString();
        var services = new ServiceCollection()
            .AddDbContext<SensorDbContext>(o => o.UseInMemoryDatabase(dbName))
            .BuildServiceProvider();

        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SensorDbContext>();
            db.Sensors.AddRange(sensors);
            db.SaveChanges();
        }

        var clock = new FakeTimeProvider(Start);
        var monitor = new SensorMonitor(services.GetRequiredService<IServiceScopeFactory>(),
            TestHelpers.Config(), clock, NullLogger<SensorMonitor>.Instance);
        return (monitor, services, clock);
    }

    private static Dictionary<string, SensorState> States(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<SensorDbContext>()
            .Sensors.ToDictionary(s => s.Id, s => s.State);
    }

    [Fact]
    public async Task AliveStandbySensors_ArePromoted_UpToFive()
    {
        var (monitor, services, _) = Create(Enumerable.Range(1, 7)
            .Select(i => S($"S{i}", SensorState.Standby, 1)).ToArray());

        await monitor.CheckAsync(CancellationToken.None);

        var states = States(services);
        Assert.Equal(5, states.Values.Count(v => v == SensorState.Active));
        Assert.Equal(2, states.Values.Count(v => v == SensorState.Standby));
    }

    [Fact]
    public async Task SilentActiveSensor_IsReplacedByAliveStandby()
    {
        var (monitor, services, _) = Create(
            S("S1", SensorState.Active, 1), S("S2", SensorState.Active, 1),
            S("S3", SensorState.Active, 1), S("S4", SensorState.Active, 1),
            S("S5", SensorState.Active, 11),          // ćuti duže od 10 s
            S("S6", SensorState.Standby, 1));

        await monitor.CheckAsync(CancellationToken.None);

        var states = States(services);
        Assert.Equal(SensorState.Standby, states["S5"]);
        Assert.Equal(SensorState.Active, states["S6"]);
        Assert.Equal(5, states.Values.Count(v => v == SensorState.Active));
    }

    [Fact]
    public async Task DeadStandbySensor_IsNotPromoted()
    {
        var (monitor, services, _) = Create(
            S("S1", SensorState.Active, 1), S("S2", SensorState.Active, 1),
            S("S3", SensorState.Active, 1), S("S4", SensorState.Active, 1),
            S("S5", SensorState.Standby, 30));        // ne javlja se, ne sme da postane aktivan

        await monitor.CheckAsync(CancellationToken.None);

        var states = States(services);
        Assert.Equal(SensorState.Standby, states["S5"]);
        Assert.Equal(4, states.Values.Count(v => v == SensorState.Active));
    }

    [Fact]
    public async Task MoreThanFiveActive_ExtraGoesToStandby()
    {
        var (monitor, services, _) = Create(Enumerable.Range(1, 6)
            .Select(i => S($"S{i}", SensorState.Active, 1)).ToArray());

        await monitor.CheckAsync(CancellationToken.None);

        Assert.Equal(5, States(services).Values.Count(v => v == SensorState.Active));
    }

    [Fact]
    public async Task BlockedSensor_IsBlocked_ThenStandbyAfterBlockExpires()
    {
        var blocked = S("S1", SensorState.Active, 1);
        blocked.BlockedUntilUtc = Start.UtcDateTime.AddSeconds(30);
        var (monitor, services, clock) = Create(blocked);

        await monitor.CheckAsync(CancellationToken.None);
        Assert.Equal(SensorState.Blocked, States(services)["S1"]);

        clock.Advance(TimeSpan.FromSeconds(31));
        await monitor.CheckAsync(CancellationToken.None);
        Assert.Equal(SensorState.Standby, States(services)["S1"]);
    }
}