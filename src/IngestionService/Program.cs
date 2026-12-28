using IngestionService.Ingestion;
using IngestionService.Security;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts;
using Shared.Data;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSensorDb(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IngestionHandler>();

builder.Services.AddSingleton<SensorRateLimiter>();

// Drugi sloj DoS zaštite: ograničenje po IP adresi, pre bilo kakve obrade poruke
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("per-ip", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Ingest:MaxRequestsPerIpPerSecond", 100),
            Window = TimeSpan.FromSeconds(1),
            QueueLimit = 0
        }));
});

// Bezbednost poruka: dok Emina biblioteka nije gotova, postoji samo razvojni režim.
// Bez Security:Mode = Dev servis se namerno ne pokreće, da nikad ne radi nezaštićen u Docker-u.
var securityMode = builder.Configuration["Security:Mode"];
if (securityMode == "Dev")
    builder.Services.AddSingleton<IEnvelopeOpener, DevPlainEnvelopeOpener>();
else
    throw new InvalidOperationException("Security:Mode nije podešen (privremeno je podržan samo 'Dev').");

var app = builder.Build();

app.UseRateLimiter();

app.MapGet("/api/ingest/health", async (SensorDbContext db) => Results.Ok(new
{
    status = "ok",
    sensors = await db.Sensors.CountAsync(),
    measurements = await db.Measurements.CountAsync(),
    serverTimeUtc = DateTime.UtcNow
}));

app.MapPost("/api/ingest/measurements", async (
    SecureEnvelope env, IngestionHandler handler, ILogger<Program> log, CancellationToken ct) =>
{
    var r = await handler.HandleAsync(env, ct);

    if (r.Outcome == IngestOutcome.Accepted)
        log.LogInformation("Merenje {SensorId}#{MessageId}: {Value} (alarm {Priority})",
            env.SensorId, env.MessageId, r.Reading!.Value, r.Reading.AlarmPriority);
    else
        log.LogWarning("Odbijena poruka {SensorId}#{MessageId}: {Outcome} - {Reason}",
            env.SensorId, env.MessageId, r.Outcome, r.Message);

    return r.Outcome switch
    {
        IngestOutcome.Accepted => Results.Accepted(),
        IngestOutcome.Invalid => Results.BadRequest(r.Message),
        IngestOutcome.BadSignature or IngestOutcome.UnknownSensor => Results.Unauthorized(),
        IngestOutcome.Replay => Results.Conflict(r.Message),
        IngestOutcome.Blocked => Results.Problem(r.Message, statusCode: StatusCodes.Status429TooManyRequests),
        _ => Results.StatusCode(500)
    };
}).RequireRateLimiting("per-ip");

app.Run();