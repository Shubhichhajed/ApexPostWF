<#
  Week 6 A4, investigations 1 and 2. Creates fictional shipments with many scans through the API (Development only:
  uses /dev/token), then calls the list endpoint in a loop so CPU/memory can be observed in VS Diagnostic Tools.

    ./tools/week6/seed-scan-load.ps1 -Shipments 20 -ScansPerShipment 100 -ListCalls 200
#>
param(
    [string]$BaseUrl = "https://localhost:7001",
    [int]$Shipments = 20,
    [int]$ScansPerShipment = 100,
    [int]$ListCalls = 200,
    [string]$CourierId = "courier-demo-01"
)
$ErrorActionPreference = "Stop"

function Get-DevToken([hashtable]$body) {
    (Invoke-RestMethod -Method Post -Uri "$BaseUrl/dev/token" -ContentType "application/json" -Body ($body | ConvertTo-Json)).access_token
}
$admin = @{ Authorization = "Bearer " + (Get-DevToken @{ role = "Admin" }) }
$courier = @{ Authorization = "Bearer " + (Get-DevToken @{ role = "Courier"; courierId = $CourierId }) }

$base = Get-Random -Minimum 50000000 -Maximum 59000000
for ($i = 0; $i -lt $Shipments; $i++) {
    $tracking = "APX-{0:D8}" -f ($base + $i)
    $shipment = @{ trackingNumber = $tracking; weight = 2.5; recipientName = "Load Test $i"; recipientPhone = "+44 20 7946 0958";
                   recipientAddress = "100 Example Avenue"; recipientCity = "Springfield" }
    Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/v2/shipments" -Headers $admin -ContentType "application/json" -Body ($shipment | ConvertTo-Json) | Out-Null

    # Uploads in chunks of 100 (the API limit). With -ScansPerShipment 101 and the old courier uploader this is the investigation 1 data.
    $scans = 1..$ScansPerShipment | ForEach-Object {
        @{ scanId = "scan::$([guid]::NewGuid())"; scanType = "InTransit"; courierId = $CourierId; location = "Hub $_";
           scannedAtUtc = (Get-Date).ToUniversalTime().AddMinutes(-$_).ToString("o") }
    }
    for ($start = 0; $start -lt $scans.Count; $start += 100) {
        $chunk = $scans[$start..([Math]::Min($start + 99, $scans.Count - 1))]
        Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/v2/shipments/$tracking/scans" -Headers $courier `
            -ContentType "application/json" -Body (@{ scans = @($chunk) } | ConvertTo-Json -Depth 4) | Out-Null
    }
    Write-Host "Seeded $tracking with $ScansPerShipment scans"
}

Write-Host "Calling GET /api/v2/shipments?pageSize=50 $ListCalls times (take Diagnostic Tools snapshots now)..."
$watch = [Diagnostics.Stopwatch]::StartNew()
for ($i = 0; $i -lt $ListCalls; $i++) {
    Invoke-RestMethod -Uri "$BaseUrl/api/v2/shipments?pageSize=50" -Headers $admin | Out-Null
}
Write-Host ("Average {0:N1} ms per list call" -f ($watch.ElapsedMilliseconds / $ListCalls))
