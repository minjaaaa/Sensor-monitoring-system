namespace Shared.Contracts;

// Jedno merenje senzora, pre sifrovanja.
public record SensorReading(
    string SensorId,
    long MessageId,            // raste za 1 posle svake poslate poruke
    DateTime SentAtUtc,        // vreme slanja u UTC-u, ispravljeno NTP pomerajem
    string TimeZoneId,         // npr. "Europe/Belgrade"
    double Value,
    DataQuality Quality,
    int AlarmPriority);        // 0 = bez alarma, 1, 2, 3
