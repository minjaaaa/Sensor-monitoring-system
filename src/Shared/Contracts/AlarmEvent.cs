namespace Shared.Contracts;

// IngestionService -> NotificationService (POST /internal/alarms) i SignalR dogadjaj AlarmRaised
public record AlarmEvent(
    string SensorId,
    double Value,
    int Priority,
    DateTime MeasuredAtUtc);

// Odgovor na GET /api/ingest/sensors/{id}/status
public record SensorStatusResponse(string SensorId, SensorState State);
