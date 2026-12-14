# Week 6 evidence (screenshots)

Save each screenshot here with the file name below so the links in the Week 6 documents resolve.
Crop to the relevant part; make sure no real secret, token or personal data is visible (fictional data only).

| File | What it must show | Used in |
|---|---|---|
| `sonar-01-baseline-overview.png` | Project overview for analysis `baseline` (gate, bugs, vulnerabilities, hotspots, smells, coverage, duplications) | QUALITY-REPORT §2 |
| `sonar-02-baseline-issues.png` | Issues tab, baseline, filtered to Critical/Blocker and S3776 | QUALITY-REPORT §2, §4 |
| `sonar-03-quality-gate.png` | "ApexPost Week 6" gate conditions | QUALITY-REPORT §3 |
| `sonar-04-hotspots.png` | Security Hotspots tab, all reviewed | QUALITY-REPORT §4.3, SECURITY-FINDINGS §1 |
| `sonar-05-after-overview.png` | Overview for analysis `week6` | QUALITY-REPORT §5 |
| `sonar-06-after-gate-passed.png` | Quality gate Passed with new-code coverage | QUALITY-REPORT §5 |
| `sast-01-demo-sqli-found.png` | EF1002 / S2077 on the `week6-vuln-demo` vulnerable commit | SECURITY-FINDINGS §2 |
| `sast-02-demo-xss-found.png` | Burp reflection (and CA3002 if raised) on the vulnerable commit | SECURITY-FINDINGS §2 |
| `sast-03-demo-fixed.png` | Same scans on the fix commit: finding gone | SECURITY-FINDINGS §2 |
| `sast-04-vulnerable-packages.png` | `dotnet list package --vulnerable --include-transitive` output | SECURITY-FINDINGS A-13 |
| `sast-05-gitleaks.png` | gitleaks summary over the full history | SECURITY-FINDINGS A-05 |
| `burp-01-auth-*.png` … `burp-04-hdr-*.png` | One per row of the Burp table (Repeater request + response) | SECURITY-FINDINGS §4 |
| `debug-01-conditional-breakpoint.png` | Stopped at `batch.Count > 100`, Locals visible | DEBUGGING-LOG 1 |
| `debug-02-tracepoint-output.png` | Output window with tracepoint messages | DEBUGGING-LOG 1 |
| `debug-03-memory-diff-before.png`, `debug-04-memory-diff-after.png` | Memory Usage snapshot diff (ApiScanRecord count) | DEBUGGING-LOG 2 |
| `debug-05-cpu-hotpath.png`, `debug-06-events-sql.png` | CPU hot path, Events view with the SQL | DEBUGGING-LOG 2 |
| `debug-07-counters.png` | dotnet-counters GC heap growing (leak) | DEBUGGING-LOG 3 |
| `debug-08-dumpheap-stat.png`, `debug-09-gcroot.png`, `debug-10-clrstack-hang.png` | dotnet-dump analyze output | DEBUGGING-LOG 3 |
| `obs-01-structured-log.png` | Seq event with properties (CorrelationId, TraceId, UserId, masked values) | OBSERVABILITY §2 |
| `obs-02-traceparent.png` | Burp: admin → API request with `traceparent` header | OBSERVABILITY §4 |
| `obs-03-trace.png` | Jaeger / App Insights end-to-end trace Admin → API → SQL | OBSERVABILITY §4 |
| `obs-04-custom-span.png` | `ScanUpload.Process` span with its tags | OBSERVABILITY §4 |
| `obs-05-logs-same-traceid.png` | Logs filtered by the same trace ID | OBSERVABILITY §4 |
| `obs-06-metric.png` | `apexpost.scans.batch_size` / `apexpost.scans.uploaded` | OBSERVABILITY §3 |
| `admin-01-login.png` … `admin-09-*.png` | Login, session-expired banner, dashboard, list with filters, details + scans, create with server validation errors, edit 409, delete confirm, Manager 403 | ADMIN-PANEL |

Generated (commit them too): `sonar-baseline-export.md`, `sonar-week6-export.md` – written by `tools/week6/sonar-export.ps1` from the SonarQube Web API; they hold the numbers for QUALITY-REPORT sections 2 and 5.

Never put dump files, log files or `.env` files in this folder.
