<#
  Week 6 A1: SonarQube analysis of the whole solution with Week 5 coverage imported (coverlet, OpenCover format).

  Prerequisites:
    docker compose -f docker-compose.week6.yml up -d sonarqube
    Create a project "apexpost" and a user token in SonarQube, then:  $env:SONAR_TOKEN = "<token>"   (never commit it)

  Usage:
    ./tools/week6/sonar-scan.ps1                       # unit + courier + admin tests (no database needed)
    ./tools/week6/sonar-scan.ps1 -IncludeIntegration   # also the SQL Server integration suites (LocalDB or APEXPOST_TEST_CONNECTION)
    ./tools/week6/sonar-scan.ps1 -Label baseline       # tags the analysis so the baseline is easy to find in Activity
#>
param(
    [string]$HostUrl = "http://localhost:9000",
    [string]$ProjectKey = "apexpost",
    [string]$Label = "week6",
    [switch]$IncludeIntegration
)
$ErrorActionPreference = "Stop"
if (-not $env:SONAR_TOKEN) { throw "Set `$env:SONAR_TOKEN to a SonarQube user token first." }

dotnet tool update --global dotnet-sonarscanner | Out-Null

Remove-Item -Recurse -Force TestResults -ErrorAction SilentlyContinue

dotnet sonarscanner begin `
    /k:"$ProjectKey" /n:"ApexPost Logistics" /v:"$Label" `
    /d:sonar.host.url="$HostUrl" /d:sonar.token="$env:SONAR_TOKEN" `
    /d:sonar.cs.opencover.reportsPaths="TestResults/**/coverage.opencover.xml" `
    /d:sonar.cs.vstest.reportsPaths="TestResults/**/*.trx" `
    /d:sonar.exclusions="**/obj/**,**/bin/**,**/Migrations/**,**/wwwroot/lib/**,contracts/**,sql/**,database/**" `
    /d:sonar.coverage.exclusions="tests/**,**/Migrations/**,**/Program.cs,src/ApexPost.Api/Diagnostics/**,src/ApexPost.Courier.Offline.Console/**,src/ApexPost.Client.Consumer/**" `
    /d:sonar.cpd.exclusions="tests/**,**/Migrations/**"

dotnet build ApexPost.sln -c Release --no-incremental

$projects = @(
    "tests/ApexPost.UnitTests",
    "tests/ApexPost.Courier.Tests",
    "tests/ApexPost.Admin.Tests"
)
if ($IncludeIntegration) {
    $projects += "tests/ApexPost.Api.IntegrationTests", "tests/ApexPost.IntegrationTests", "tests/ApexPost.Specs"
}
foreach ($project in $projects) {
    dotnet test $project -c Release --no-build `
        --logger "trx" --results-directory TestResults `
        --collect "XPlat Code Coverage;Format=opencover"
}

dotnet sonarscanner end /d:sonar.token="$env:SONAR_TOKEN"
Write-Host "Open $HostUrl/dashboard?id=$ProjectKey and take the screenshots listed in docs/week6/README.md"
