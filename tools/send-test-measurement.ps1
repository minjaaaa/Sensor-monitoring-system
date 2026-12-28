# Šalje probne poruke IngestionService-u.
# SAMO ZA RAZVOJ (Security:Mode = Dev): Ciphertext je Base64 JSON, bez šifrovanja i potpisa.
# Primeri:
#   .\send-test-measurement.ps1 -MessageId 1
#   .\send-test-measurement.ps1 -MessageId 10 -Count 15     (DoS test: 15 poruka odjednom)
param(
    [string]$SensorId = "S1",
    [long]$MessageId = 1,
    [int]$Count = 1,
    [double]$Value = 50.0,
    [ValidateSet("Good", "Bad", "Uncertain")][string]$Quality = "Good",
    [int]$AlarmPriority = 0,
    [int]$ClockOffsetSeconds = 0,   # npr. -120 glumi senzor čiji sat kasni 2 minuta
    [string]$Url = "http://localhost:5234/api/ingest/measurements"
)

Add-Type -AssemblyName System.Net.Http
$client = [System.Net.Http.HttpClient]::new()

for ($i = 0; $i -lt $Count; $i++) {
    $id = $MessageId + $i
    $sentAt = (Get-Date).ToUniversalTime().AddSeconds($ClockOffsetSeconds).ToString("o")

    $reading = @{
        sensorId = $SensorId; messageId = $id; sentAtUtc = $sentAt
        timeZoneId = "Europe/Belgrade"; value = $Value; quality = $Quality; alarmPriority = $AlarmPriority
    } | ConvertTo-Json -Compress

    $envelope = @{
        sensorId = $SensorId; messageId = $id; sentAtUtc = $sentAt
        encryptedKey = ""; nonce = ""; tag = ""; signature = ""
        ciphertext = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($reading))
    } | ConvertTo-Json -Compress

    try {
        $content = [System.Net.Http.StringContent]::new($envelope, [Text.Encoding]::UTF8, "application/json")
        $resp = $client.PostAsync($Url, $content).GetAwaiter().GetResult()
        $body = $resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $code = [int]$resp.StatusCode
        $color = if ($code -lt 300) { "Green" } else { "Yellow" }
        Write-Host "#$id -> $code $body" -ForegroundColor $color
    }
    catch {
        Write-Host "#$id -> $($_.Exception.Message)" -ForegroundColor Red
    }
}