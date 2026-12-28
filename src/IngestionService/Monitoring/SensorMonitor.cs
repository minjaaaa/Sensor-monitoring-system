using Microsoft.EntityFrameworkCore;
using Shared.Contracts;
using Shared.Data;

namespace IngestionService.Monitoring;

// Tačka 2 zadatka: u svakom trenutku tačno N (podrazumevano 5) aktivnih senzora.
public class SensorMonitor(IServiceScopeFactory scopes, IConfiguration config,
    TimeProvider clock, ILogger<SensorMonitor> log) : BackgroundService
{
    private int _lastActiveCount = -1;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try { await CheckAsync(ct); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "SensorMonitor: greška pri proveri senzora");
            }
        }
    }

    public async Task CheckAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SensorDbContext>();
        var now = clock.GetUtcNow().UtcDateTime;
        var required = config.GetValue("Monitor:ActiveSensors", 5);
        var timeout = TimeSpan.FromSeconds(config.GetValue("Monitor:InactiveAfterSeconds", 10));

        var sensors = await db.Sensors.ToListAsync(ct);

        // 1. Blokade i neaktivni senzori
        foreach (var s in sensors)
        {
            var blocked = s.BlockedUntilUtc > now;
            if (blocked && s.State != SensorState.Blocked)
            {
                s.State = SensorState.Blocked;
                log.LogWarning("Senzor {Id} je blokiran do {Until:O}", s.Id, s.BlockedUntilUtc);
            }
            else if (!blocked && s.State == SensorState.Blocked)
            {
                s.State = SensorState.Standby;
                log.LogInformation("Blokada senzora {Id} je istekla, prelazi u rezervu", s.Id);
            }
            else if (s.State == SensorState.Active && !IsAlive(s, now, timeout))
            {
                s.State = SensorState.Standby;
                log.LogWarning("Senzor {Id} se nije javio {Sec} s, postaje neaktivan", s.Id, timeout.TotalSeconds);
            }
        }

        // 2. Višak aktivnih vraćamo u rezervu (npr. posle ručne izmene u bazi)
        var active = sensors.Where(s => s.State == SensorState.Active).OrderByDescending(s => s.LastSeenUtc).ToList();
        foreach (var extra in active.Skip(required))
        {
            extra.State = SensorState.Standby;
            log.LogInformation("Senzor {Id} vraćen u rezervu (više od {N} aktivnih)", extra.Id, required);
        }

        // 3. Manjak dopunjavamo živim rezervnim senzorima, prvo onima koji su se poslednji javili
        var missing = required - Math.Min(active.Count, required);
        var promoted = sensors
            .Where(s => s.State == SensorState.Standby && IsAlive(s, now, timeout))
            .OrderByDescending(s => s.LastSeenUtc)
            .Take(missing)
            .ToList();
        foreach (var s in promoted)
        {
            s.State = SensorState.Active;
            log.LogInformation("Senzor {Id} aktiviran", s.Id);
        }

        await db.SaveChangesAsync(ct);

        var activeNow = sensors.Count(s => s.State == SensorState.Active);
        if (activeNow != _lastActiveCount)
        {
            if (activeNow < required)
                log.LogWarning("Aktivno {Active} od potrebnih {Required} senzora: nema dovoljno živih rezervnih", activeNow, required);
            else
                log.LogInformation("Aktivno {Active} senzora: {Ids}", activeNow,
                    string.Join(", ", sensors.Where(s => s.State == SensorState.Active).Select(s => s.Id)));
            _lastActiveCount = activeNow;
        }
    }

    private static bool IsAlive(Sensor s, DateTime now, TimeSpan timeout) =>
        s.LastSeenUtc is { } seen && now - seen <= timeout;
}