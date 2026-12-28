# Glumi senzore koji svake 2 s pitaju server za svoje stanje (dok Emin SensorClient nije gotov).
# Primer: .\poll-status.ps1 -SensorIds S1,S2,S3      Zaustavljanje: Ctrl + C
param(
    [string]$SensorIds = "S1",
    [int]$IntervalSeconds = 2,
    [string]$BaseUrl = "http://localhost:5234"
)

Add-Type -AssemblyName System.Net.Http
$client = [System.Net.Http.HttpClient]::new()
$ids = $SensorIds -split ','

while ($true) {
    $line = foreach ($id in $ids) {
        try {
            $resp = $client.GetAsync("$BaseUrl/api/ingest/sensors/$id/status").GetAwaiter().GetResult()
            if ($resp.IsSuccessStatusCode) {
                $state = ($resp.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json).state
                "$id=$state"
            } else { "$id=$([int]$resp.StatusCode)" }
        } catch { "$id=greška" }
    }
    Write-Host "$(Get-Date -Format HH:mm:ss)  $($line -join '  ')"
    Start-Sleep -Seconds $IntervalSeconds
}