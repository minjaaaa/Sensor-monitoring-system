using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Shared.Contracts;

namespace IngestionService.Security;

// Proverava potpis i dešifruje poruku senzora.
public interface IEnvelopeOpener
{
    SensorReading Open(SecureEnvelope envelope);
}

public class EnvelopeRejectedException(string reason) : Exception(reason);

// SAMO ZA RAZVOJ, dok Emina biblioteka (Shared/Security) ne bude gotova:
// Ciphertext je Base64 JSON bez šifrovanja, a potpis se ne proverava.
// Uključuje se samo sa Security:Mode = Dev (appsettings.Development.json).
public class DevPlainEnvelopeOpener : IEnvelopeOpener
{
    private static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public SensorReading Open(SecureEnvelope envelope)
    {
        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(envelope.Ciphertext));
            return JsonSerializer.Deserialize<SensorReading>(json, Json)
                   ?? throw new EnvelopeRejectedException("Prazna poruka.");
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            throw new EnvelopeRejectedException("Neispravan sadržaj poruke.");
        }
    }
}