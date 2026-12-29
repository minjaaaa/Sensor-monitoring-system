namespace IngestionService.Alarms;

// Uzima alarme iz reda i šalje ih NotificationService-u (POST /internal/alarms).
public class AlarmForwarder(AlarmQueue queue, IHttpClientFactory httpFactory,
    ILogger<AlarmForwarder> log) : BackgroundService
{
    public const string HttpClientName = "notification";

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var http = httpFactory.CreateClient(HttpClientName);

        await foreach (var alarm in queue.ReadAllAsync(ct))
        {
            try
            {
                var resp = await http.PostAsJsonAsync("/internal/alarms", alarm, ct);
                if (resp.IsSuccessStatusCode)
                    log.LogInformation("Alarm {SensorId} (prioritet {Priority}) prosleđen", alarm.SensorId, alarm.Priority);
                else
                    log.LogWarning("NotificationService je vratio {Status} za alarm {SensorId}", (int)resp.StatusCode, alarm.SensorId);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning("NotificationService nije dostupan, alarm {SensorId} (prioritet {Priority}, vrednost {Value}) nije prosleđen: {Error}",
                    alarm.SensorId, alarm.Priority, alarm.Value, e.Message);
            }
        }
    }
}