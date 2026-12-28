# Šalje jednu probnu poruku IngestionService-u.
# SAMO ZA RAZVOJ (Security:Mode = Dev): Ciphertext je Base64 JSON, bez šifrovanja i potpisa.
param(
    [string]$SensorId = "S1",
    [long]$MessageId = 1,
    [double]$Value = 50.0,
    [ValidateSet("Good", "Bad", "Uncertain")][string]$Quality = "Good",
    [int]$AlarmPriority = 0,
    [int]$ClockOffsetSeconds = 0,   # npr. -120 glumi senzor čiji sat kasni 2 minuta
    [string]$Url = "http://localhost:5234/api/ingest/measurements"
)

$sentAt = (Get-Date).ToUniversalTime().AddSeconds($ClockOffsetSeconds).ToString("o")

$reading = @{
    sensorId = $SensorId; messageId = $MessageId; sentAtUtc = $sentAt
    timeZoneId = "Europe/Belgrade"; value = $Value; quality = $Quality; alarmPriority = $AlarmPriority
} | ConvertTo-Json -Compress

$envelope = @{
    sensorId = $SensorId; messageId = $MessageId; sentAtUtc = $sentAt
    encryptedKey = ""; nonce = ""; tag = ""; signature = ""
    ciphertext = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($reading))
} | ConvertTo-Json -Compress

try {
    $r = Invoke-WebRequest -Method Post -Uri $Url -ContentType "application/json" -Body $envelope -UseBasicParsing
    Write-Host "$($r.StatusCode) $($r.StatusDescription)" -ForegroundColor Green
}
catch {
    if ($_.Exception.Response) {
        Write-Host "$([int]$_.Exception.Response.StatusCode) $($_.ErrorDetails.Message)" -ForegroundColor Yellow
    } else {
        Write-Host $_.Exception.Message -ForegroundColor Red
    }
}