using Shared.Contracts;

namespace Shared.Data;

// Senzor koji je ikada bio deo sistema (tačka 2: evidencija poslednje poruke).
public class Sensor
{
    public string Id { get; set; } = "";
    public string TimeZoneId { get; set; } = "UTC";
    public double MinTemp { get; set; }
    public double MaxTemp { get; set; }
    public DataQuality Quality { get; set; } = DataQuality.Good;
    public double Alarm1 { get; set; }          // granica za prioritet 1
    public double Alarm2 { get; set; }          // granica za prioritet 2
    public double Alarm3 { get; set; }          // granica za prioritet 3
    public SensorState State { get; set; } = SensorState.Standby;
    public DateTime? LastSeenUtc { get; set; }  // poslednja primljena poruka
    public long LastMessageId { get; set; }     // za zaštitu od replay napada
    public DateTime? BlockedUntilUtc { get; set; }

    public List<Measurement> Measurements { get; set; } = new();
}

// Sirovo merenje koje je poslao senzor.
public class Measurement
{
    public long Id { get; set; }
    public string SensorId { get; set; } = "";
    public Sensor? Sensor { get; set; }
    public double Value { get; set; }
    public DateTime MeasuredAtUtc { get; set; }  // vreme senzora (SentAtUtc)
    public DateTime ReceivedAtUtc { get; set; }  // vreme prijema na serveru
    public DataQuality Quality { get; set; }
    public int AlarmPriority { get; set; }       // 0 = bez alarma, 1, 2, 3
    public bool IsConsensus { get; set; }        // uvek false za sirova merenja
}

// Konsenzus vrednost za jedan minut (piše je ConsensusService).
public class ConsensusValue
{
    public long Id { get; set; }
    public DateTime WindowStartUtc { get; set; }
    public DateTime WindowEndUtc { get; set; }
    public double Value { get; set; }
    public int SensorsUsed { get; set; }
    public bool IsConsensus { get; set; } = true;
}