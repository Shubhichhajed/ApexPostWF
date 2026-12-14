<#
  Week 6 A1: one-time set-up of the local SonarQube project and the "ApexPost Week 6" quality gate.
  Run it once, AFTER SonarQube is up and you have a user token, and BEFORE the baseline scan.

  What it does (all through the SonarQube Web API, so the gate is reproducible and reviewable in Git):
    1. waits until the server reports status UP
    2. creates the project "apexpost" (skipped if it exists)
    3. sets New Code = "Previous version", so the "week6" analysis is compared with the "baseline" analysis
    4. creates (or resets) the quality gate "ApexPost Week 6" with the conditions from QUALITY-REPORT.md section 3
    5. assigns the gate to the project

  Usage (PowerShell 5.1 or 7):
    $env:SONAR_TOKEN = "<user token of the admin account>"     # never commit it
    ./tools/week6/sonar-setup.ps1

  The token must be a *User* token of an administrator (My Account -> Security -> Generate Tokens -> Type: User token).
  A "Project analysis" or "Global analysis" token cannot create quality gates.
#>
param(
    [string]$HostUrl = "http://localhost:9000",
    [string]$ProjectKey = "apexpost",
    [string]$ProjectName = "ApexPost Logistics",
    [string]$GateName = "ApexPost Week 6"
)
$ErrorActionPreference = "Stop"
if (-not $env:SONAR_TOKEN) { throw "Set `$env:SONAR_TOKEN to a SonarQube user token first." }
$headers = @{ Authorization = "Bearer $($env:SONAR_TOKEN)" }

function Invoke-Sonar([string]$Method, [string]$Path, [hashtable]$Body = @{}) {
    $uri = "$HostUrl/$Path"
    if ($Method -eq "Get") { return Invoke-RestMethod -Method Get -Uri $uri -Headers $headers -Body $Body }
    return Invoke-RestMethod -Method Post -Uri $uri -Headers $headers -Body $Body
}

# 1. Wait for the server (first start takes 1-3 minutes).
Write-Host "Waiting for SonarQube at $HostUrl ..."
$deadline = (Get-Date).AddMinutes(5)
while ($true) {
    try {
        $status = Invoke-RestMethod -Uri "$HostUrl/api/system/status"
        if ($status.status -eq "UP") { break }
        Write-Host "  status: $($status.status)"
    } catch { Write-Host "  not reachable yet" }
    if ((Get-Date) -gt $deadline) { throw "SonarQube did not reach status UP within 5 minutes. Check 'docker compose -f docker-compose.week6.yml logs sonarqube'." }
    Start-Sleep -Seconds 5
}
$version = Invoke-RestMethod -Uri "$HostUrl/api/server/version"
Write-Host "SonarQube $version is UP."

# 2. Project.
$existing = Invoke-Sonar Get "api/projects/search" @{ projects = $ProjectKey }
if ($existing.components.Count -eq 0) {
    Invoke-Sonar Post "api/projects/create" @{ project = $ProjectKey; name = $ProjectName } | Out-Null
    Write-Host "Created project '$ProjectKey'."
} else {
    Write-Host "Project '$ProjectKey' already exists."
}

# 3. New code definition: previous version (baseline -> week6).
Invoke-Sonar Post "api/new_code_periods/set" @{ project = $ProjectKey; type = "PREVIOUS_VERSION" } | Out-Null
Write-Host "New code definition: Previous version."

# 4. Quality gate. Each condition lists the MQR-mode metric first and the Standard-Experience metric as a fallback,
#    because SonarQube Community Build defaults to MQR mode but older images / switched instances use the legacy keys.
$conditions = @(
    @{ Metrics = @("new_coverage");                                                            Op = "LT"; Error = "70";  Why = "New code coverage >= 70 %" },
    @{ Metrics = @("new_duplicated_lines_density");                                            Op = "GT"; Error = "3";   Why = "New duplicated lines <= 3 %" },
    @{ Metrics = @("new_software_quality_blocker_issues", "new_blocker_violations");           Op = "GT"; Error = "0";   Why = "No new Blocker issues" },
    @{ Metrics = @("new_software_quality_high_issues", "new_critical_violations");             Op = "GT"; Error = "0";   Why = "No new High/Critical issues" },
    @{ Metrics = @("new_security_hotspots_reviewed");                                          Op = "LT"; Error = "100"; Why = "Every new security hotspot reviewed" },
    @{ Metrics = @("new_software_quality_security_rating", "new_security_rating");             Op = "GT"; Error = "1";   Why = "Security rating on new code = A" },
    @{ Metrics = @("new_software_quality_reliability_rating", "new_reliability_rating");       Op = "GT"; Error = "1";   Why = "Reliability rating on new code = A" },
    @{ Metrics = @("new_software_quality_maintainability_rating", "new_maintainability_rating"); Op = "GT"; Error = "1"; Why = "Maintainability rating on new code = A" }
)

$gate = $null
try { $gate = Invoke-Sonar Get "api/qualitygates/show" @{ name = $GateName } } catch { $gate = $null }
if ($null -eq $gate) {
    Invoke-Sonar Post "api/qualitygates/create" @{ name = $GateName } | Out-Null
    Write-Host "Created quality gate '$GateName'."
} else {
    Write-Host "Quality gate '$GateName' already exists."
}
# Reset: newer servers pre-fill a new gate with the "Sonar way" conditions, and a re-run must not duplicate rows,
# so remove whatever is there and add exactly the list above.
$gate = Invoke-Sonar Get "api/qualitygates/show" @{ name = $GateName }
foreach ($c in @($gate.conditions)) {
    if ($null -ne $c -and $c.id) { Invoke-Sonar Post "api/qualitygates/delete_condition" @{ id = $c.id } | Out-Null }
}

foreach ($condition in $conditions) {
    $added = $false
    foreach ($metric in $condition.Metrics) {
        try {
            Invoke-Sonar Post "api/qualitygates/create_condition" @{ gateName = $GateName; metric = $metric; op = $condition.Op; error = $condition.Error } | Out-Null
            Write-Host ("  + {0,-45} {1} {2,-4}  ({3})" -f $metric, $condition.Op, $condition.Error, $condition.Why)
            $added = $true
            break
        } catch {
            Write-Host "    metric '$metric' not accepted by this server, trying the next key"
        }
    }
    if (-not $added) { Write-Warning "Could not add condition '$($condition.Why)'. Add it by hand in Quality Gates and note it in QUALITY-REPORT.md." }
}

# 5. Assign the gate to the project.
Invoke-Sonar Post "api/qualitygates/select" @{ gateName = $GateName; projectKey = $ProjectKey } | Out-Null
Write-Host "Assigned '$GateName' to '$ProjectKey'."
Write-Host ""
Write-Host "Next: ./tools/week6/sonar-scan.ps1 -Label baseline -Ref 98e2d38"
Write-Host "Screenshot for QUALITY-REPORT section 3: $HostUrl/quality_gates -> '$GateName' -> docs/week6/sonar-03-quality-gate.png"
