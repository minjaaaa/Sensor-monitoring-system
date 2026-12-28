namespace Shared.Contracts;

// Ono sto senzor zaista salje na POST /api/ingest/measurements.
public record SecureEnvelope(
    string SensorId,
    long MessageId,
    DateTime SentAtUtc,
    string EncryptedKey,       // AES kljuc sifrovan RSA javnim kljucem servera (Base64)
    string Nonce,              // AES-GCM nonce (Base64)
    string Ciphertext,         // sifrovan SensorReading kao JSON (Base64)
    string Tag,                // AES-GCM tag (Base64)
    string Signature);         // ECDSA potpis senzora nad svim poljima iznad (Base64)
