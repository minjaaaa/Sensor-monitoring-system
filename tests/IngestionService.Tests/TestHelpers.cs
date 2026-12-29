using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Shared.Contracts;
using Shared.Data;

namespace IngestionService.Tests;

public static class TestHelpers
{
    // Nova prazna baza u memoriji za svaki test
    public static SensorDbContext NewDb() =>
        new(new DbContextOptionsBuilder<SensorDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    // Konfiguracija bez ključeva → koriste se podrazumevane vrednosti iz koda (10 poruka/s, 30 s, 5 aktivnih...)
    public static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(v => v.Key, v => (string?)v.Value))
            .Build();

    public static Sensor ActiveSensor(string id) =>
        new() { Id = id, State = SensorState.Active, Quality = DataQuality.Good };

    // Poruka u razvojnom formatu (Ciphertext = Base64 JSON), isto što šalje tools/send-test-measurement.ps1
    public static SecureEnvelope Envelope(string sensorId, long messageId, DateTime sentAtUtc,
        double value = 50, int alarmPriority = 0)
    {
        var reading = new SensorReading(sensorId, messageId, sentAtUtc, "Europe/Belgrade",
            value, DataQuality.Good, alarmPriority);
        var json = JsonSerializer.Serialize(reading, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return new SecureEnvelope(sensorId, messageId, sentAtUtc, "", "",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(json)), "", "");
    }
}