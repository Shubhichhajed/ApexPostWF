<#
  Week 6 A2: the two non-Sonar scanners plus a secret scan of the whole Git history.
  Output goes to artifacts/security (git-ignored). Copy the relevant lines into SECURITY-FINDINGS.md.

    1. dotnet list package --vulnerable --include-transitive   (NuGet advisories, direct and transitive)
    2. .NET analyzers with every security rule enabled         (CA2100 SQL, CA3001-CA3012 injection, CA5350+ crypto, ...)
    3. gitleaks over the full history (Docker)                 (connection strings, JWT keys, API keys ever committed)
#>
$ErrorActionPreference = "Stop"
$out = "artifacts/security"
New-Item -ItemType Directory -Force $out | Out-Null

Write-Host "1/3 Vulnerable packages..."
dotnet restore ApexPost.sln | Out-Null
dotnet list ApexPost.sln package --vulnerable --include-transitive | Tee-Object "$out/vulnerable-packages.txt"

Write-Host "2/3 .NET security analyzers (warnings are reported, not treated as errors)..."
dotnet build ApexPost.sln -c Release --no-incremental `
    -p:AnalysisModeSecurity=All -p:EnableNETAnalyzers=true -p:TreatWarningsAsErrors=false `
    | Tee-Object "$out/analyzers-build.txt" | Out-Null
Select-String -Path "$out/analyzers-build.txt" -Pattern "warning CA(2100|2300|2301|2302|2305|2310|2315|2321|2326|2327|2328|2329|2330|2350|2351|2352|2353|2354|2355|2356|2361|2362|30\d\d|31\d\d|5\d\d\d)" |
    ForEach-Object { $_.Line } | Sort-Object -Unique | Tee-Object "$out/analyzers-security-warnings.txt"

Write-Host "3/3 Secret scan of every commit (gitleaks)..."
docker run --rm -v "${PWD}:/repo" zricethezav/gitleaks:latest detect --source /repo --log-opts="--all" --redact -v `
    --report-path /repo/artifacts/security/gitleaks.json
Write-Host "Done. See $out"
