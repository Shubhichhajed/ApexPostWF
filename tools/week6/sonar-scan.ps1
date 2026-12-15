<#
  Week 6 A1: SonarQube analysis of the whole solution with Week 5 coverage imported (coverlet, OpenCover format).

  Prerequisites (see QUALITY-REPORT.md section 1):
    docker compose -f docker-compose.week6.yml up -d sonarqube
    $env:SONAR_TOKEN = "<user token>"          # never commit it
    ./tools/week6/sonar-setup.ps1              # once: project, new-code definition, quality gate

  Usage:
    ./tools/week6/sonar-scan.ps1 -Label baseline -Ref 98e2d38   # baseline: analyses the Week 5 merge commit in a temporary worktree
    ./tools/week6/sonar-scan.ps1 -Label week6                   # after: analyses the current checkout
    add -IncludeIntegration to also run the SQL Server suites (LocalDB or APEXPOST_TEST_CONNECTION)

  Why -Ref uses a worktree: this script did not exist at commit 98e2d38, so "git switch 98e2d38" followed by
  running the script fails. The worktree checks the old commit out into a temp folder while the script keeps
  running from the current branch. Your working copy is not touched.

  Why sonar.projectDate is set for -Ref: with New Code = "Previous version", SonarQube decides which lines are new
  by comparing each line's Git date with the date of the previous analysis. If the baseline were analysed with
  today's date, every Week 6 line (committed earlier than today) would count as old and "coverage on new code"
  would be empty. Dating the baseline analysis with the commit's own date fixes that.
  Run the baseline FIRST: SonarQube refuses an analysis dated earlier than the project's last analysis.
#>
param(
    [string]$HostUrl = "http://localhost:9000",
    [string]$ProjectKey = "apexpost",
    [string]$Label = "week6",
    [string]$Ref = "",
    [switch]$IncludeIntegration
)
$ErrorActionPreference = "Stop"
if (-not $env:SONAR_TOKEN) { throw "Set `$env:SONAR_TOKEN to a SonarQube user token first." }

function Assert-LastExitCode([string]$What) {
    if ($LASTEXITCODE -ne 0) { throw "$What failed with exit code $LASTEXITCODE." }
}

# Removes the temp worktree without failing if it is already gone. (In Windows PowerShell 5.1, redirecting a native
# command's stderr while $ErrorActionPreference is "Stop" throws, so the preference is relaxed only here.)
function Remove-ScanWorktree([string]$Root, [string]$Path) {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        if (Test-Path $Path) { git -C $Root worktree remove --force $Path | Out-Null }
        Remove-Item -Recurse -Force $Path -ErrorAction SilentlyContinue
        git -C $Root worktree prune | Out-Null
    } finally { $ErrorActionPreference = $previous }
}

dotnet tool update --global dotnet-sonarscanner | Out-Null
Assert-LastExitCode "Installing dotnet-sonarscanner"

$repoRoot = (git rev-parse --show-toplevel).Trim()
$worktree = $null
$extraArgs = @()

if ($Ref) {
    $commit = (git -C $repoRoot rev-parse --verify "$Ref^{commit}").Trim()
    Assert-LastExitCode "Resolving $Ref"
    $commitDate = (git -C $repoRoot log -1 --format=%cs $commit).Trim()     # yyyy-MM-dd
    # A new folder per run: a folder left by an earlier, interrupted run (often still locked by the .NET build
    # server) can then never block this one. Old folders are cleaned up when possible.
    $tempRoot = [IO.Path]::GetTempPath()
    Get-ChildItem -Path $tempRoot -Directory -Filter "apexpost-sonar-*" -ErrorAction SilentlyContinue |
        ForEach-Object { Remove-ScanWorktree $repoRoot $_.FullName }
    $worktree = Join-Path $tempRoot ("apexpost-sonar-{0}-{1}" -f $Label, (Get-Date -Format "yyyyMMddHHmmss"))
    git -C $repoRoot worktree add --detach $worktree $commit
    Assert-LastExitCode "Creating the worktree for $Ref"
    $extraArgs += "/d:sonar.projectDate=$commitDate"
    Write-Host "Analysing $Ref ($commit, committed $commitDate) in $worktree"
    Push-Location $worktree
} else {
    Push-Location $repoRoot
}

try {
    Remove-Item -Recurse -Force TestResults, .sonarqube -ErrorAction SilentlyContinue

    $begin = @(
        "sonarscanner", "begin",
        "/k:$ProjectKey", "/n:ApexPost Logistics", "/v:$Label",
        "/d:sonar.host.url=$HostUrl", "/d:sonar.token=$($env:SONAR_TOKEN)",
        "/d:sonar.scm.provider=git",
        "/d:sonar.cs.opencover.reportsPaths=TestResults/**/coverage.opencover.xml",
        "/d:sonar.cs.vstest.reportsPaths=TestResults/**/*.trx",
        "/d:sonar.exclusions=**/obj/**,**/bin/**,**/Migrations/**,**/wwwroot/lib/**,contracts/**,sql/**,database/**",
        "/d:sonar.coverage.exclusions=tests/**,**/Migrations/**,**/Program.cs,src/ApexPost.Api/Diagnostics/**,src/ApexPost.Courier.Offline.Console/**,src/ApexPost.Client.Consumer/**",
        "/d:sonar.cpd.exclusions=tests/**,**/Migrations/**"
    ) + $extraArgs
    & dotnet @begin
    Assert-LastExitCode "sonarscanner begin"

    # TreatWarningsAsErrors is on in Directory.Build.props; Sonar's own analyzer warnings must not break this build.
    dotnet build ApexPost.sln -c Release --no-incremental -p:TreatWarningsAsErrors=false
    Assert-LastExitCode "dotnet build"

    $projects = @("tests/ApexPost.UnitTests", "tests/ApexPost.Courier.Tests", "tests/ApexPost.Admin.Tests")
    if ($IncludeIntegration) {
        $projects += "tests/ApexPost.Api.IntegrationTests", "tests/ApexPost.IntegrationTests", "tests/ApexPost.Specs"
    }

    $failed = @()
    foreach ($project in $projects) {
        if (-not (Test-Path $project)) {
            Write-Host "Skipping $project (not present at this commit)."
            continue
        }
        dotnet test $project -c Release --no-build `
            --logger "trx" --results-directory TestResults `
            --collect "XPlat Code Coverage;Format=opencover"
        if ($LASTEXITCODE -ne 0) { $failed += $project }
    }

    $coverageFiles = @(Get-ChildItem -Path TestResults -Recurse -Filter coverage.opencover.xml -ErrorAction SilentlyContinue)
    Write-Host "Coverage files found: $($coverageFiles.Count)"
    if ($coverageFiles.Count -eq 0) { Write-Warning "No coverage.opencover.xml was produced; Sonar will show 0 % coverage." }

    & dotnet sonarscanner end "/d:sonar.token=$($env:SONAR_TOKEN)"
    Assert-LastExitCode "sonarscanner end"

    if ($failed.Count -gt 0) {
        Write-Warning "Tests failed in: $($failed -join ', '). The analysis was still uploaded, but the Week 5/6 suite must be green before you record the numbers."
    }
} finally {
    Pop-Location
    if ($worktree) {
        # Release file locks held by the MSBuild / Roslyn build servers before deleting the temp folder.
        dotnet build-server shutdown | Out-Null
        Remove-ScanWorktree $repoRoot $worktree
    }
}

Write-Host ""
Write-Host "Wait about 30 s for SonarQube to process the report, then:"
Write-Host "  ./tools/week6/sonar-export.ps1 -Label $Label      # writes docs/week6/sonar-$Label-export.md with the numbers"
Write-Host "  open $HostUrl/dashboard?id=$ProjectKey and take the screenshots listed in docs/week6/README.md"
