using Microsoft.EntityFrameworkCore;
using Shared.Data;

var builder = WebApplication.CreateBuilder(args);

// Baza: konekcioni string iz konfiguracije (user-secrets lokalno, env promenljiva u Docker-u)
builder.Services.AddSensorDb(builder.Configuration);

var app = builder.Build();

// Provera da servis radi i vidi bazu
app.MapGet("/api/ingest/health", async (SensorDbContext db) => Results.Ok(new
{
    status = "ok",
    sensors = await db.Sensors.CountAsync(),
    measurements = await db.Measurements.CountAsync(),
    serverTimeUtc = DateTime.UtcNow
}));

app.Run();