# Week 6 A1 – Code Quality and Quality Gate (SonarQube)

> **Status of this report:** the code changes, the quality-gate definition and the scan commands below are final.
> Every cell marked **`TO FILL`** must be copied from your own SonarQube run (baseline on commit `98e2d38`,
> after-numbers on `week6-security-admin`), with the matching screenshot saved under `docs/week6/`.
> Do not type numbers that SonarQube did not show.

## 1. Setup

| Item | Value |
|---|---|
| Server | SonarQube Community Edition in Docker: `docker compose -f docker-compose.week6.yml up -d sonarqube` → http://localhost:9000 |
| Scanner | `dotnet-sonarscanner` (installed by the script) |
| Scripts | `tools/week6/sonar-setup.ps1` (project, new-code definition, quality gate through the Web API) · `tools/week6/sonar-scan.ps1` (Windows; `sonar-scan.sh` for the current checkout only) · `tools/week6/sonar-export.ps1` (numbers, Blocker/Critical issues, S3776 issues and hotspots to `docs/week6/sonar-<label>-export.md`) |
| Coverage | coverlet collector, **OpenCover** format: `--collect "XPlat Code Coverage;Format=opencover"` → `TestResults/**/coverage.opencover.xml`, imported with `sonar.cs.opencover.reportsPaths` |
| Test results | TRX → `sonar.cs.vstest.reportsPaths` |
| Exclusions | `obj/bin`, EF `Migrations`, `contracts/`, `sql/`, `database/` (generated or SQL, not C# we wrote). Coverage also excludes `tests/**`, `Program.cs` composition roots, the dev-only `Diagnostics` repro endpoints and the two console harnesses. |
| Token | `$env:SONAR_TOKEN` only; never in a file |

```powershell
# 0. Start SonarQube (Docker Desktop running; first start takes 1-3 minutes) and open http://localhost:9000
docker compose -f docker-compose.week6.yml up -d sonarqube
#    log in admin/admin, set a new password, then My Account -> Security -> Generate token (type: User token)
$env:SONAR_TOKEN = "<the token>"                     # this terminal only, never in a file

# 1. Once: project "apexpost", New Code = Previous version, quality gate "ApexPost Week 6" (section 3), assigned
./tools/week6/sonar-setup.ps1

# 2. Baseline FIRST - the Week 5 merge commit, analysed in a temporary worktree and dated with its commit date
./tools/week6/sonar-scan.ps1 -Label baseline -Ref 98e2d38     # add -IncludeIntegration if LocalDB is available
./tools/week6/sonar-export.ps1 -Label baseline                # -> docs/week6/sonar-baseline-export.md

# 3. After - current master (Week 6 merged)
./tools/week6/sonar-scan.ps1 -Label week6
./tools/week6/sonar-export.ps1 -Label week6                   # -> docs/week6/sonar-week6-export.md
```

The baseline is run from a worktree because the scripts did not exist at `98e2d38`, and it is dated with that commit's date (`sonar.projectDate`) because New Code = *Previous version* decides which lines are new from their Git dates: a baseline analysed with today's date would make every Week 6 line look old and leave *coverage on new code* empty. The numbers in sections 2 and 5 are copied from the two export files, which are generated from the SonarQube Web API.

## 2. Baseline (commit `98e2d38`, before fixes)

Screenshot: `docs/week6/sonar-01-baseline-overview.png`, `docs/week6/sonar-02-baseline-issues.png`

| Metric | Baseline |
|---|---|
| Quality gate (default "Sonar way") | TO FILL (Passed/Failed) |
| Bugs (Reliability) | TO FILL |
| Vulnerabilities (Security) | TO FILL |
| Security hotspots (to review) | TO FILL |
| Code smells (Maintainability) | TO FILL |
| Coverage | TO FILL % |
| Duplications | TO FILL % |
| Technical debt | TO FILL (e.g. 1d 2h) |
| Debt ratio | TO FILL % |

## 3. Quality gate: "ApexPost Week 6"

Created by `tools/week6/sonar-setup.ps1` through the SonarQube Web API (so the definition is versioned with the code) and assigned to the project; the same result as **Quality Gates → Create** by hand. In MQR mode (the Community Build default) the script uses the *software quality* metric keys (`new_software_quality_blocker_issues`, `new_software_quality_high_issues`, `new_software_quality_*_rating`) and falls back to the legacy keys on servers in Standard Experience. Screenshot: `docs/week6/sonar-03-quality-gate.png`.

| Condition (on New Code) | Operator | Value | Why |
|---|---|---|---|
| Coverage | is less than | **70 %** | Lab requirement; new code is mostly services, mappers and security helpers, all unit-testable. |
| Duplicated lines (%) | is greater than | 3 % | v1/v2 controllers are frozen contracts; nothing new should be copied. |
| Blocker issues (`new_blocker_violations`) | is greater than | **0** | "No new Critical or Blocker issues". In MQR mode the equivalent metric is *Blocker severity issues*. |
| Critical issues (`new_critical_violations`) | is greater than | **0** | Same. In MQR mode: *High severity issues*. |
| Security hotspots reviewed | is less than | **100 %** | "Every security hotspot reviewed". |
| Security rating | is worse than | A | No new vulnerability ships. |
| Reliability rating | is worse than | A | No new bug ships. |
| Maintainability rating | is worse than | A | Keeps debt ratio on new code under 5 %. |

## 4. Fixes made

### 4.1 Cognitive complexity (rule `csharpsquid:S3776`, threshold 15)

| Method | Before | After | Commit |
|---|---|---|---|
| `CounterService.ChangePaidTransactionAsync` (Application) | ≈ 17 (hand count below; confirm with the S3776 issue text in the baseline) | ≈ 4 | `1c7076a` |

Hand count of the original method (Sonar rules: +1 per `if`/`else`/`foreach`/logical-operator sequence, + nesting for nested structures and lambdas):
`if (inactive)` 1 · `if (A && B)` 2 · `if (refund) … else` 2 · `Where(… && …)` 1 · `foreach` 1 · `FirstOrDefault(… && …)` 1 · `foreach` 1 · nested `if (cancelled) continue` 2 · `foreach (… && …)` 2 · nested `if (IsLow)` 2 · `if (refund) … else` 2 = **17**.

The method now reads as the business steps (check rules → void/refund → return stock → cancel money orders → save once → notify), each in its own method:
`EnsureCanChangePaidTransaction`, `ReturnRetailStockAsync`, `ReturnedQuantities`, `CancelMoneyOrdersAsync`, `RaiseLowStockNotifications`.

**Tests still green:** the method had no unit tests, so pinning tests were written first and kept unchanged across the refactor:
`tests/ApexPost.UnitTests/Application/CounterServiceVoidRefundTests.cs` (stock returned once per SKU across case-different lines, active money orders cancelled and cancelled ones untouched, exactly one `SaveChangesAsync`, refund event raised, administrator cross-branch allowed, and the three rule failures with their exact messages and no save).

`ShipmentService.UploadScansAsync` was also split (loop body → `ProcessScanAsync`, outcome switch → `ScanInsertOutcomes.Apply`, set-up → `EnsureMetadataExistsAsync`) so each step is unit-testable (`Week6RefactorTests`). It was **not** above the threshold, so it is not counted as the cognitive-complexity fix.

### 4.2 Code smells (at least three)

| # | Rule | Where | Fix | Commit |
|---|---|---|---|---|
| 1 | `S1118` Utility classes should not have public constructors | `src/ApexPost.Api/Program.cs` (`public partial class Program {}`) | `protected Program()` constructor (also in the new Admin project) | `148b571` |
| 2 | `S1192` String literals should not be duplicated | `ShipmentService` / `ShipmentMetadataStore` / `ShipmentStatusRules`: `"Created"` ×5 | `ShipmentStatusNames.Created` + `IsCreated()` | `5f74153` |
| 3 | `S3358` Ternary operators should not be nested | `AppSeeder.SeedAsync` (rate weight) | `MaximumWeightFor(level)` switch expression | `c51dbd0` |
| 4 | `S3776` (see 4.1) | `CounterService` | split | `1c7076a` |
| 5 | Dead code / unbounded query | `ShipmentMetadataStore.GetAllAsync` (unused, loaded every row with every scan) | removed | `5f74153` |

Map each row to the matching issue in the baseline issue list (Issues tab filtered by rule) and add the issue link or screenshot. If your baseline shows other Critical/Major smells in Week 6 code, fix them the same way and add rows.

### 4.3 Critical / Blocker issues

| Issue (rule, file:line from Sonar) | Decision | Reason |
|---|---|---|
| TO FILL from the baseline list | Fixed / False positive | … |

Expected hotspots and how they are reviewed (mark each **Safe** or **Fixed** in the Security Hotspots tab, screenshot `docs/week6/sonar-04-hotspots.png`):

| Hotspot | File | Review |
|---|---|---|
| `S2077` SQL built from a string | `tests/ApexPost.IntegrationTests/Authentication/ApexPostWebFactory.cs:47` | **Safe**: test-only; the database name is generated from a GUID inside the test, never from input. |
| `S2068`/`S6418` hard-coded credential | `tests/ApexPost.Api.IntegrationTests/Infrastructure/ApiTestHost.cs` (`test-only-signing-key-not-a-secret-…`) | **Safe**: key exists only in the in-memory test host; tokens signed with it are not valid for any real environment. |
| `S5332` clear-text protocol | `appsettings*.json` / Seq `http://localhost:5341`, OTLP `http://localhost:4317` | **Safe**: localhost-only development telemetry; the API and admin panel themselves are HTTPS-only. |
| `S4507` debug features | `UseSwaggerUI`, `/dev/token`, `/dev/diagnostics/*` | **Safe**: mapped only inside `IsDevelopment()`; the diagnostics endpoints also need `Diagnostics:EnableFaultScenarios=true`. |
| `S4790`/`S2245` weak hash / pseudo-random | `PartnerApiKeyValidator` (SHA-256 before `FixedTimeEquals`), `Client.Consumer` (`Random.Shared` for fictional tracking numbers) | **Safe**: SHA-256 is used to equalise length, not to store a secret; the random number is not security-relevant. |

### 4.4 Suppressed or changed rules

No rule was switched off in the quality profile and there are no `#pragma warning disable` / `[SuppressMessage]` additions in Week 6 code. Two scanner settings narrow what is measured, and why:

- `sonar.exclusions` for EF Core **Migrations** and generated contracts: generated code, not written by hand; its smells cannot be fixed without regenerating.
- `sonar.coverage.exclusions` for `Program.cs` and the dev-only `Diagnostics` repro endpoints: composition roots are covered by the integration tests (which need SQL Server and may not run in every scan); the diagnostics endpoints exist only to be broken on purpose.

## 5. After (branch `week6-security-admin`)

Screenshots: `docs/week6/sonar-05-after-overview.png`, `docs/week6/sonar-06-after-gate-passed.png`

| Metric | Baseline | After | Change |
|---|---|---|---|
| Quality gate | TO FILL | TO FILL (target: Passed) | |
| Bugs | TO FILL | TO FILL | |
| Vulnerabilities | TO FILL | TO FILL | |
| Security hotspots (reviewed %) | TO FILL | TO FILL (target 100 %) | |
| Code smells | TO FILL | TO FILL | |
| Coverage (overall / new code) | TO FILL | TO FILL / TO FILL (target ≥ 70 %) | |
| Duplications | TO FILL | TO FILL | |
| Technical debt / ratio | TO FILL | TO FILL | |

Tests added in Week 6 (all part of the coverage import): `ScanVisibilityTests`, `ApiSecurityHeadersTests`, `StaffLoginAndTokenTests`, `Week6RefactorTests`, `CounterServiceVoidRefundTests`, `SensitiveDataMaskingTests`, `CorrelationIdTests`, `UploadBatchLimitTests`, `FieldProtectionTests`, `Week6SecurityEndpointTests` (integration) and the new `ApexPost.Admin.Tests` project.
