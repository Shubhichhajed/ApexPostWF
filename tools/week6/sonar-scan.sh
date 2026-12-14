#!/usr/bin/env bash
# Week 6 A1 (bash version of sonar-scan.ps1). Usage: SONAR_TOKEN=... ./tools/week6/sonar-scan.sh [--integration] [label]
# Analyses the current checkout. For the baseline use the PowerShell script (-Ref 98e2d38), which also dates the
# analysis correctly; see QUALITY-REPORT.md section 1.
set -euo pipefail
HOST_URL="${SONAR_HOST_URL:-http://localhost:9000}"
PROJECT_KEY="${SONAR_PROJECT_KEY:-apexpost}"
INTEGRATION=false
LABEL="week6"
for arg in "$@"; do
  case "$arg" in
    --integration) INTEGRATION=true ;;
    *) LABEL="$arg" ;;
  esac
done
: "${SONAR_TOKEN:?Set SONAR_TOKEN to a SonarQube user token first}"

dotnet tool update --global dotnet-sonarscanner >/dev/null
export PATH="$PATH:$HOME/.dotnet/tools"
rm -rf TestResults

dotnet sonarscanner begin /k:"$PROJECT_KEY" /n:"ApexPost Logistics" /v:"$LABEL" \
  /d:sonar.host.url="$HOST_URL" /d:sonar.token="$SONAR_TOKEN" \
  /d:sonar.cs.opencover.reportsPaths="TestResults/**/coverage.opencover.xml" \
  /d:sonar.cs.vstest.reportsPaths="TestResults/**/*.trx" \
  /d:sonar.exclusions="**/obj/**,**/bin/**,**/Migrations/**,**/wwwroot/lib/**,contracts/**,sql/**,database/**" \
  /d:sonar.coverage.exclusions="tests/**,**/Migrations/**,**/Program.cs,src/ApexPost.Api/Diagnostics/**,src/ApexPost.Courier.Offline.Console/**,src/ApexPost.Client.Consumer/**" \
  /d:sonar.cpd.exclusions="tests/**,**/Migrations/**"

dotnet build ApexPost.sln -c Release --no-incremental -p:TreatWarningsAsErrors=false

projects=(tests/ApexPost.UnitTests tests/ApexPost.Courier.Tests tests/ApexPost.Admin.Tests)
if [ "$INTEGRATION" = true ]; then
  projects+=(tests/ApexPost.Api.IntegrationTests tests/ApexPost.IntegrationTests tests/ApexPost.Specs)
fi
for project in "${projects[@]}"; do
  if [ ! -d "$project" ]; then echo "Skipping $project (not present at this commit)"; continue; fi
  dotnet test "$project" -c Release --no-build --logger trx --results-directory TestResults \
    --collect "XPlat Code Coverage;Format=opencover"
done

dotnet sonarscanner end /d:sonar.token="$SONAR_TOKEN"
echo "Open $HOST_URL/dashboard?id=$PROJECT_KEY"
