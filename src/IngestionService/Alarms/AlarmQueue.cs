using System.Threading.Channels;
using Shared.Contracts;

namespace IngestionService.Alarms;

// Red alarma između prijema merenja i slanja NotificationService-u.
// Prijem samo upiše alarm u red i odmah odgovara senzoru.
public class AlarmQueue
{
    private readonly Channel<AlarmEvent> _channel = Channel.CreateBounded<AlarmEvent>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest });

    public bool Enqueue(AlarmEvent alarm) => _channel.Writer.TryWrite(alarm);

    public IAsyncEnumerable<AlarmEvent> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}