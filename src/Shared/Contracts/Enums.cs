namespace Shared.Contracts;

// Kvalitet podataka senzora (tekst zadatka: GOOD, BAD, UNCERTAIN)
public enum DataQuality
{
    Good,
    Bad,
    Uncertain
}

// Stanje senzora koje vraca GET /api/ingest/sensors/{id}/status
public enum SensorState
{
    Active,
    Standby,
    Blocked
}
