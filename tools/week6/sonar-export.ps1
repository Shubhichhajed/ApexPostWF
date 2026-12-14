<#
  Week 6 A1: exports the numbers of the latest SonarQube analysis to docs/week6/sonar-<label>-export.md, straight
  from the SonarQube Web API, so the tables in QUALITY-REPORT.md are copied from SonarQube and never retyped.

  Run it right after each scan (it always reads the project's LATEST analysis):
    ./tools/week6/sonar-scan.ps1 -Label baseline -Ref 98e2d38 ; ./tools/week6/sonar-export.ps1 -Label baseline
    ./tools/week6/sonar-scan.ps1 -Label week6                 ; ./tools/week6/sonar-export.ps1 -Label week6

  The export is safe to commit: it holds metric values, rule keys, file paths and line numbers, no source code or secrets.
#>
param(
    [string]$HostUrl = "http://localhost:9000",
    [string]$ProjectKey = "apexpost",
    [Parameter(Mandatory = $true)][string]$Label
)
$ErrorActionPreference = "Stop"
if (-not $env:SONAR_TOKEN) { throw "Set `$env:SONAR_TOKEN to a SonarQube user token first." }
$headers = @{ Authorization = "Bearer $($env:SONAR_TOKEN)" }

function Get-Sonar([string]$Path, [hashtable]$Query = @{}) {
    Invoke-RestMethod -Method Get -Uri "$HostUrl/$Path" -Headers $headers -Body $Query
}

# Wait until no background task is pending, so we read the analysis that was just uploaded.
for ($i = 0; $i -lt 60; $i++) {
    $queue = Get-Sonar "api/ce/component" @{ component = $ProjectKey }
    if (@($queue.queue).Count -eq 0) { break }
    Write-Host "Waiting for SonarQube to finish processing the report ..."
    Start-Sleep -Seconds 5
}
if ($queue.current -and $queue.current.status -ne "SUCCESS") {
    throw "The last background task ended with status '$($queue.current.status)'. Open $HostUrl/project/background_tasks?id=$ProjectKey to see why."
}

# Latest analysis (version label + date) so the export can be matched to the scan.
$analysis = @((Get-Sonar "api/project_analyses/search" @{ project = $ProjectKey; ps = 1 }).analyses)[0]
if ($analysis.projectVersion -ne $Label) {
    Write-Warning "The latest analysis has version '$($analysis.projectVersion)', not '$Label'. Did the scan for '$Label' run last?"
}

# Metric values. Each metric is asked for separately because SonarQube rejects the whole request if one key
# does not exist on this server (MQR mode and Standard Experience use different keys).
function Get-Measure([string]$Metric) {
    try {
        $r = Get-Sonar "api/measures/component" @{ component = $ProjectKey; metricKeys = $Metric }
        $m = @($r.component.measures)[0]
        if ($null -eq $m) { return $null }
        if ($null -ne $m.value) { return [string]$m.value }
        if ($null -ne $m.period -and $null -ne $m.period.value) { return [string]$m.period.value }
        if ($null -ne $m.periods) { return [string](@($m.periods)[0].value) }
        return $null
    } catch { return $null }
}
function Format-Debt($minutes) {
    if ($null -eq $minutes) { return "n/a" }
    $total = [int]$minutes
    $days = [math]::Floor($total / 480); $rest = $total % 480       # SonarQube uses 8-hour days
    $hours = [math]::Floor($rest / 60); $mins = $rest % 60
    $parts = @()
    if ($days -gt 0) { $parts += "${days}d" }
    if ($hours -gt 0) { $parts += "${hours}h" }
    if ($mins -gt 0 -or $parts.Count -eq 0) { $parts += "${mins}min" }
    return ($parts -join " ") + " ($total min)"
}
function Format-Rating($value) {
    if ($null -eq $value) { return "n/a" }
    $letters = @{ "1" = "A"; "2" = "B"; "3" = "C"; "4" = "D"; "5" = "E" }
    $key = [string][int][double]$value
    if ($letters.ContainsKey($key)) { return $letters[$key] }
    return [string]$value
}
function Show([string]$value, [string]$suffix = "") {
    if ($null -eq $value -or $value -eq "") { return "n/a" }
    return "$value$suffix"
}

$gate = (Get-Sonar "api/qualitygates/project_status" @{ projectKey = $ProjectKey }).projectStatus
$gateName = "?"
try { $gateName = (Get-Sonar "api/qualitygates/get_by_project" @{ project = $ProjectKey }).qualityGate.name } catch { }

$rows = [ordered]@{
    "Quality gate ($gateName)"                       = $gate.status
    "Bugs (legacy metric)"                           = Show (Get-Measure "bugs")
    "Vulnerabilities (legacy metric)"                = Show (Get-Measure "vulnerabilities")
    "Code smells (legacy metric)"                    = Show (Get-Measure "code_smells")
    "Reliability issues (MQR)"                       = Show (Get-Measure "software_quality_reliability_issues")
    "Security issues (MQR)"                          = Show (Get-Measure "software_quality_security_issues")
    "Maintainability issues (MQR)"                   = Show (Get-Measure "software_quality_maintainability_issues")
    "Security hotspots"                              = Show (Get-Measure "security_hotspots")
    "Security hotspots reviewed"                     = Show (Get-Measure "security_hotspots_reviewed") " %"
    "Coverage (overall)"                             = Show (Get-Measure "coverage") " %"
    "Lines to cover / uncovered"                     = "$(Show (Get-Measure 'lines_to_cover')) / $(Show (Get-Measure 'uncovered_lines'))"
    "Duplications (overall)"                         = Show (Get-Measure "duplicated_lines_density") " %"
    "Technical debt"                                 = Format-Debt (Get-Measure "sqale_index")
    "Debt ratio"                                     = Show (Get-Measure "sqale_debt_ratio") " %"
    "Maintainability rating"                         = Format-Rating (Get-Measure "sqale_rating")
    "Reliability rating"                             = Format-Rating (Get-Measure "reliability_rating")
    "Security rating"                                = Format-Rating (Get-Measure "security_rating")
    "Lines of code"                                  = Show (Get-Measure "ncloc")
    "Cognitive complexity (total)"                   = Show (Get-Measure "cognitive_complexity")
    "New code: coverage"                             = Show (Get-Measure "new_coverage") " %"
    "New code: duplications"                         = Show (Get-Measure "new_duplicated_lines_density") " %"
    "New code: lines"                                = Show (Get-Measure "new_lines")
    "New code: hotspots reviewed"                    = Show (Get-Measure "new_security_hotspots_reviewed") " %"
}

$out = New-Object System.Collections.Generic.List[string]
$out.Add("# SonarQube export - analysis ``$Label``")
$out.Add("")
$out.Add("Generated by ``tools/week6/sonar-export.ps1`` from the SonarQube Web API. Do not edit by hand.")
$out.Add("")
$out.Add("| Item | Value |")
$out.Add("|---|---|")
$out.Add("| Server | SonarQube $(Invoke-RestMethod -Uri "$HostUrl/api/server/version") at $HostUrl |")
$out.Add("| Project | ``$ProjectKey`` |")
$out.Add("| Analysis version / date | ``$($analysis.projectVersion)`` / $($analysis.date) |")
$out.Add("| Exported at | $((Get-Date).ToString('yyyy-MM-dd HH:mm zzz')) |")
$out.Add("")
$out.Add("## Metrics")
$out.Add("")
$out.Add("| Metric | Value |")
$out.Add("|---|---|")
foreach ($k in $rows.Keys) { $out.Add("| $k | $($rows[$k]) |") }

$out.Add("")
$out.Add("## Quality gate conditions")
$out.Add("")
$out.Add("| Metric | Comparator | Threshold | Actual | Status |")
$out.Add("|---|---|---|---|---|")
foreach ($c in @($gate.conditions)) {
    if ($null -eq $c) { continue }
    $out.Add("| $($c.metricKey) | $($c.comparator) | $($c.errorThreshold) | $($c.actualValue) | $($c.status) |")
}
if (@($gate.conditions).Count -eq 0) { $out.Add("| (no conditions evaluated - normal for the first analysis; the gate is computed from the second analysis on) | | | | |") }

function Add-IssueTable([string]$Title, [hashtable]$Query) {
    $Query["componentKeys"] = $ProjectKey
    $Query["ps"] = 500
    $Query["resolved"] = "false"
    $issues = @((Get-Sonar "api/issues/search" $Query).issues)
    $out.Add("")
    $out.Add("## $Title ($($issues.Count))")
    $out.Add("")
    if ($issues.Count -eq 0) { $out.Add("None."); return }
    $out.Add("| Rule | Severity | File:line | Message |")
    $out.Add("|---|---|---|---|")
    foreach ($i in $issues) {
        $file = ($i.component -replace "^$([regex]::Escape($ProjectKey)):", "")
        $message = ($i.message -replace "\|", "\|")
        $out.Add("| ``$($i.rule)`` | $($i.severity) | ``${file}:$($i.line)`` | $message |")
    }
}

Add-IssueTable "Blocker and Critical issues (for QUALITY-REPORT 4.3)" @{ severities = "BLOCKER,CRITICAL" }
Add-IssueTable "Cognitive complexity, rule S3776 (for QUALITY-REPORT 4.1)" @{ rules = "csharpsquid:S3776" }
Add-IssueTable "Code smells fixed in Week 6, rules S1118 / S1192 / S3358 (for QUALITY-REPORT 4.2)" @{ rules = "csharpsquid:S1118,csharpsquid:S1192,csharpsquid:S3358" }

# Security hotspots and their review status (for QUALITY-REPORT 4.3 and SECURITY-FINDINGS).
$hotspots = @((Get-Sonar "api/hotspots/search" @{ project = $ProjectKey; ps = 500 }).hotspots)
$out.Add("")
$out.Add("## Security hotspots ($($hotspots.Count))")
$out.Add("")
if ($hotspots.Count -eq 0) { $out.Add("None.") } else {
    $out.Add("| Rule | Probability | File:line | Status / resolution | Message |")
    $out.Add("|---|---|---|---|---|")
    foreach ($h in $hotspots) {
        $file = ($h.component -replace "^$([regex]::Escape($ProjectKey)):", "")
        $out.Add("| ``$($h.ruleKey)`` | $($h.vulnerabilityProbability) | ``${file}:$($h.line)`` | $($h.status) $($h.resolution) | $($h.message -replace '\|', '\|') |")
    }
}

$target = Join-Path (Join-Path ((git rev-parse --show-toplevel).Trim()) "docs") "week6"
New-Item -ItemType Directory -Force -Path $target | Out-Null
$file = Join-Path $target "sonar-$Label-export.md"
[IO.File]::WriteAllLines($file, $out, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "Wrote $file"
Write-Host "Quality gate: $($gate.status)"
