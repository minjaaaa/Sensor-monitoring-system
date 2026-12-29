using IngestionService.Alarms;
using IngestionService.Ingestion;
using IngestionService.Security;
using Shared.Contracts;
using Shared.Data;


namespace IngestionService.Ingestion;



public enum IngestOutcome { Accepted, Invalid, BadSignature, UnknownSensor, Blocked, Replay, NotActive }

public record IngestResult(IngestOutcome Outcome, string Message, SensorReading? Reading = null);

public class IngestionHandler(SensorDbContext db, IEnvelopeOpener opener, IConfiguration config,
    TimeProvider clock, SensorRateLimiter limiter, AlarmQueue alarms)
{
    public async Task<IngestResult> HandleAsync(SecureEnvelope env, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        // 1. Potpis i dešifrovanje
        SensorReading reading;
        try { reading = opener.Open(env); }
        catch (EnvelopeRejectedException e) { return new(IngestOutcome.BadSignature, e.Message); }

        // 2. Nešifrovano zaglavlje mora da se poklapa sa šifrovanim sadržajem
        if (reading.SensorId != env.SensorId || reading.MessageId != env.MessageId)
            return new(IngestOutcome.Invalid, "Zaglavlje i sadržaj poruke se ne poklapaju.");
        if (reading.AlarmPriority is < 0 or > 3)
            return new(IngestOutcome.Invalid, "AlarmPriority mora biti 0, 1, 2 ili 3.");

        // 3. Senzor mora biti poznat i ne sme biti blokiran
        var sensor = await db.Sensors.FindAsync([reading.SensorId], ct);
        if (sensor is null)
            return new(IngestOutcome.UnknownSensor, $"Nepoznat senzor {reading.SensorId}.");
        if (sensor.BlockedUntilUtc > now)
            return new(IngestOutcome.Blocked, $"Senzor je blokiran do {sensor.BlockedUntilUtc:O}.");
        // DoS zaštita: više od N poruka u sekundi od istog (proverenog) senzora → privremena blokada
        if (limiter.RegisterAndCheck(sensor.Id, now))
        {
            var blockFor = TimeSpan.FromSeconds(config.GetValue("Ingest:BlockSeconds", 60));
            sensor.BlockedUntilUtc = now + blockFor;
            await db.SaveChangesAsync(ct);
            return new(IngestOutcome.Blocked,
                $"Više od {limiter.Limit} poruka u sekundi; senzor blokiran {blockFor.TotalSeconds} s.");
        }
        // Merenja se primaju samo od aktivnih senzora (tačno 5 u sistemu)
        if (sensor.State != SensorState.Active)
            return new(IngestOutcome.NotActive, $"Senzor {sensor.Id} nije aktivan ({sensor.State}).");
        // 4. Zaštita od replay napada: ID poruke mora da raste,
        //    a vreme slanja mora biti blizu vremena servera (satovi su usklađeni NTP-om)
        if (reading.MessageId <= sensor.LastMessageId)
            return new(IngestOutcome.Replay, $"MessageId {reading.MessageId} nije veći od poslednjeg ({sensor.LastMessageId}).");

        var sentAtUtc = reading.SentAtUtc.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(reading.SentAtUtc, DateTimeKind.Utc)
            : reading.SentAtUtc.ToUniversalTime();
        var maxSkew = TimeSpan.FromSeconds(config.GetValue("Ingest:MaxClockSkewSeconds", 30));
        if ((now - sentAtUtc).Duration() > maxSkew)
            return new(IngestOutcome.Replay, $"Vreme slanja odstupa od vremena servera više od {maxSkew.TotalSeconds} s.");

        // 5. Upis merenja i evidencija poslednje poruke senzora
        db.Measurements.Add(new Measurement
        {
            SensorId = sensor.Id,
            Value = reading.Value,
            MeasuredAtUtc = sentAtUtc,
            ReceivedAtUtc = now,
            Quality = sensor.Quality == DataQuality.Bad ? DataQuality.Bad : reading.Quality,
            AlarmPriority = reading.AlarmPriority,
            IsConsensus = false
        });
        sensor.LastSeenUtc = now;
        sensor.LastMessageId = reading.MessageId;
        await db.SaveChangesAsync(ct);
        // Alarm (prioritet 1-3) ide NotificationService-u preko reda, bez čekanja
        if (reading.AlarmPriority > 0)
            alarms.Enqueue(new AlarmEvent(sensor.Id, reading.Value, reading.AlarmPriority, sentAtUtc));
        return new(IngestOutcome.Accepted, "Primljeno.", reading);
    }
}