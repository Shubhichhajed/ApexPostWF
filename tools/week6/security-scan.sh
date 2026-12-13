#!/usr/bin/env bash
# Week 6 A2 (bash version of security-scan.ps1).
set -uo pipefail
OUT=artifacts/security
mkdir -p "$OUT"
dotnet restore ApexPost.sln >/dev/null
dotnet list ApexPost.sln package --vulnerable --include-transitive | tee "$OUT/vulnerable-packages.txt"
dotnet build ApexPost.sln -c Release --no-incremental -p:AnalysisModeSecurity=All -p:EnableNETAnalyzers=true \
  -p:TreatWarningsAsErrors=false > "$OUT/analyzers-build.txt" 2>&1
grep -oE "[^ ]+\([0-9]+,[0-9]+\): warning CA(2100|23[0-9]{2}|30[0-9]{2}|31[0-9]{2}|5[0-9]{3})[^[]*" "$OUT/analyzers-build.txt" \
  | sort -u | tee "$OUT/analyzers-security-warnings.txt"
docker run --rm -v "$PWD:/repo" zricethezav/gitleaks:latest detect --source /repo --log-opts="--all" --redact -v \
  --report-path /repo/artifacts/security/gitleaks.json
