<#
  Week 6 A4, investigation 3. Reproduces a leak or hung threads with the Development-only fault scenarios and
  captures a dump OUTSIDE the repository. Dump files contain process memory (tokens, connection strings):
  never copy them into the repo; commit only screenshots and the text output of dotnet-dump analyze.

  Start the API with the scenarios enabled:
    $env:Diagnostics__EnableFaultScenarios = "true"; dotnet run --project src/ApexPost.Api --launch-profile ApexPost.Api

    ./tools/week6/dump-investigation.ps1 -Scenario leak       # 400 x 256 KB into the unbounded static cache
    ./tools/week6/dump-investigation.ps1 -Scenario fixed      # same load against the bounded cache (memory stays flat)
    ./tools/week6/dump-investigation.ps1 -Scenario hang       # 60 parallel sync-over-async requests (.Result)
#>
param(
    [ValidateSet("leak", "fixed", "hang")][string]$Scenario = "leak",
    [string]$BaseUrl = "https://localhost:7001",
    [string]$DumpFolder = (Join-Path ([IO.Path]::GetTempPath()) "apexpost-dumps")
)
$ErrorActionPreference = "Stop"
dotnet tool update --global dotnet-dump | Out-Null
dotnet tool update --global dotnet-counters | Out-Null
New-Item -ItemType Directory -Force $DumpFolder | Out-Null

$process = Get-Process -Name "ApexPost.Api" -ErrorAction Stop | Select-Object -First 1
Write-Host "ApexPost.Api PID: $($process.Id)"

switch ($Scenario) {
    "leak"  { 1..400 | ForEach-Object { Invoke-RestMethod -Method Post -Uri "$BaseUrl/dev/diagnostics/replay-cache/unbounded" | Out-Null } }
    "fixed" { 1..400 | ForEach-Object { Invoke-RestMethod -Method Post -Uri "$BaseUrl/dev/diagnostics/replay-cache/bounded" | Out-Null } }
    "hang"  {
        $jobs = 1..60 | ForEach-Object { Start-ThreadJob { param($u) try { Invoke-RestMethod -Uri "$u/dev/diagnostics/sync-over-async" -TimeoutSec 120 } catch { } } -ArgumentList $BaseUrl }
        Start-Sleep -Seconds 8   # capture while the requests are blocked
    }
}

$dump = Join-Path $DumpFolder ("apexpost-api-{0}-{1:yyyyMMdd-HHmmss}.dmp" -f $Scenario, (Get-Date))
dotnet-dump collect -p $process.Id -o $dump --type Full
Write-Host ""
Write-Host "Dump written OUTSIDE the repo: $dump"
Write-Host "Analyse it (copy the text output into DEBUGGING-LOG.md):"
Write-Host "  dotnet-dump analyze `"$dump`""
Write-Host "    > dumpheap -stat                      (look for System.Byte[] count/size)"
Write-Host "    > dumpheap -type System.Byte[] -min 200000"
Write-Host "    > gcroot <address of one large byte[]> (expect: static ConcurrentDictionary in UnboundedReplayCache)"
Write-Host "    > threadpool                          (hang: many busy worker threads)"
Write-Host "    > clrthreads ; clrstack -all          (hang: threads waiting in Task.Wait / TaskAwaiter.GetResult under SyncOverAsync)"
if ($Scenario -eq "hang") { $jobs | Wait-Job | Remove-Job }
