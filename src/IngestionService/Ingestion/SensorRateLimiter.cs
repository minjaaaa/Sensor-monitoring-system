using System.Collections.Concurrent;

namespace IngestionService.Ingestion;

// Broji poruke svakog senzora u poslednjoj sekundi (klizni prozor).
public class SensorRateLimiter(IConfiguration config)
{
    private readonly ConcurrentDictionary<string, Queue<DateTime>> _windows = new();

    public int Limit => config.GetValue("Ingest:MaxMessagesPerSecond", 10);

    // Beleži poruku i vraća true ako je senzor u poslednjoj sekundi poslao više od dozvoljenog.
    public bool RegisterAndCheck(string sensorId, DateTime nowUtc)
    {
        var window = _windows.GetOrAdd(sensorId, _ => new Queue<DateTime>());
        lock (window)
        {
            while (window.Count > 0 && nowUtc - window.Peek() >= TimeSpan.FromSeconds(1))
                window.Dequeue();
            window.Enqueue(nowUtc);
            return window.Count > Limit;
        }
    }
}