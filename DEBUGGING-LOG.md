# Week 6 A4 – Debugging and Troubleshooting Log

Three investigations, each with symptom, hypothesis, tools, evidence, root cause, fix and regression test.
The fixes and tests are in the code; the **Evidence** blocks are filled from your own debugger sessions
(screenshots in `docs/week6/`, text output pasted here). Dump files are **never** committed (`*.dmp` is in
`.gitignore`; the dump script writes to `%TEMP%`), because a dump contains process memory, including tokens and
connection strings.

| # | Technique | Bug | Fix commit | Regression test |
|---|---|---|---|---|
| 1 | Conditional breakpoint, hit count, tracepoint | 101st pending scan for one shipment made the whole group fail permanently | `30ff8aa` | `UploadBatchLimitTests` (Courier.Tests) |
| 2 | VS Diagnostic Tools (Memory Usage snapshots, CPU Usage, Events) | Shipment list loaded every scan of every shipment on the page to show one "latest scan" | `5f74153` | `Week6SecurityEndpointTests.ListShipments_LatestScanIsTheNewestOne_WithoutLoadingEveryScan` |
| 3 | Memory dump (`dotnet-dump collect/analyze`: `dumpheap -stat`, `gcroot`, `clrstack`, `threadpool`) | Unbounded static cache (leak) and sync-over-async (`.Result`) starving the thread pool – reproduced on purpose | dev-only repro + `BoundedReplayCache` | `Week6RefactorTests.BoundedReplayCache_ManyAdds_NeverExceedsCapacity` |

---

## Investigation 1 – the 101st scan (conditional breakpoint + tracepoint)

**Symptom.** After a long offline period the courier console reported *"Sync complete: 0 accepted, 0 duplicates, 101 rejected"* and every scan for one parcel went to **Failed** locally, although each scan on its own was valid. Smaller sync runs were fine. The Part A "Simulate Sync" path (`OutboxService.SyncPendingScansAsync()` without a batch size) and any `Sync:BatchSize` above 100 are affected.

**Hypothesis.** Something depends on the *number* of scans for one tracking number. The API's `ScanUploadRequest.Scans` has `[MaxLength(100)]`, so a request with 101 scans would get 400, and the uploader treats 400 as permanent.

**Tools.**
- **Conditional breakpoint** in `src/ApexPost.Courier/Sync/ApiShipmentUploader.cs` on the line `var response = await api.UploadScansAsync(...)` with condition `batch.Count > 100` – stops only for the bad request, not for the many normal ones.
- **Hit-count breakpoint** on the `foreach (var scan in batch)` line inside `catch (ApiProblemException ex) when (ex.IsPermanent)` with *hit count ≥ 1* – proves the permanent-failure branch runs.
- **Tracepoint** (breakpoint → *Actions* → log a message, *Continue execution*) in `OutboxService.ProcessBatchAsync`: `Batch of {batch.Count} scans, first {batch[0].Id}, tracking {batch[0].TrackingNumber}` – prints every batch in the Output window without stopping.

**How to reproduce** (code before the fix, in a throw-away worktree):
```powershell
./tools/week6/reproduce-101st-scan.ps1      # worktree of 30ff8aa~1 + tools/week6/repro/Upload101ScansRepro.cs
# open the worktree's ApexPost.sln, set the three breakpoints above, Debug the test Upload101ScansRepro
```

**Evidence** (fill in):
- `docs/week6/debug-01-conditional-breakpoint.png` – stopped with `batch.Count == 101` (Locals window visible).
- `docs/week6/debug-02-tracepoint-output.png` – Output window lines from the tracepoint.
- Exception at the permanent-failure branch: `ApiProblemException` status `400`, message: TO FILL.

**Root cause.** `ApiShipmentUploader` grouped scans by tracking number but never split a group. A group larger than the API limit produced one request with more than 100 scans → `400 ValidationProblemDetails` → `ApiProblemException.IsPermanent` → every scan in the group was marked `Rejected` (and becomes `Failed` locally, so it is never retried). It is a data-dependent bug: it needs ≥ 101 pending scans *for the same shipment* in one sync run.

**Fix** (`30ff8aa`). `SplitIntoRequests` groups by tracking number and then `Chunk(MaxScansPerRequest = 100)`. No other behaviour changes: grouping is still case-insensitive and a transient failure still stops the run.

**Regression test.** `tests/ApexPost.Courier.Tests/UploadBatchLimitTests.cs` – a stub that behaves like the API (400 above 100 scans): 101 scans → 2 requests, 0 rejected; `SplitIntoRequests` for 1/100/101/250 scans; grouping across case variants.

---

## Investigation 2 – shipment list allocations (VS Diagnostic Tools)

**Symptom.** `GET /api/v2/shipments?pageSize=50` slowed down and the API's working set grew in steps as couriers uploaded more scans, although the list response shows only *one* latest scan per shipment.

**Hypothesis.** The list query materialises far more data than it returns: `GetByTrackingNumbersAsync` used `.Include(x => x.Scans)`, so a page of 50 shipments with 100 scans each creates 5 000 `ApiScanRecord` objects per request, to keep 50.

**Tools.**
- **Memory Usage** tool (Debug → Windows → Show Diagnostic Tools, *Heap profiling* on): snapshot 1 after warm-up, run the load, snapshot 2; *View Diff* → sort by *Count Diff*; look at `ApexPost.Api.Services.ApiScanRecord` and `List<ApiScanRecord>`.
- **CPU Usage**: record during the load, *Open details* → hot path in `ShipmentMetadataStore.GetByTrackingNumbersAsync` / EF materialisation.
- **Events** view: the EF Core `Microsoft.EntityFrameworkCore.Database.Command` events (Information in Development) show the query with the `LEFT JOIN [ShipmentScans]` and the row count.
- Load generator: `./tools/week6/seed-scan-load.ps1 -Shipments 20 -ScansPerShipment 100 -ListCalls 200` (fictional data, Development only).

**How to compare before/after.**
```powershell
git worktree add ../apexpost-before 5f74153~1     # code before the fix
# run each version under the debugger with Diagnostic Tools, same seed + load, same snapshots
```

**Evidence** (fill in):

| Measurement (same load) | Before (`5f74153~1`) | After (`5f74153`) |
|---|---|---|
| `ApiScanRecord` objects created per list call (snapshot diff ÷ calls) | TO FILL | TO FILL (≤ 50) |
| Managed heap growth over 200 calls | TO FILL MB | TO FILL MB |
| Average list call time (script output) | TO FILL ms | TO FILL ms |
| Rows returned by the scans query (Events/EF log) | TO FILL | TO FILL |

Screenshots: `docs/week6/debug-03-memory-diff-before.png`, `debug-04-memory-diff-after.png`, `debug-05-cpu-hotpath.png`, `debug-06-events-sql.png`.

**Root cause.** Over-fetching: a navigation `Include` used for a summary. The cost grows with *scans per shipment*, not with page size, so it was invisible with Week 4 test data (one or two scans).

**Fix** (`5f74153`). The list path now runs two set-based queries for the page: metadata **without** scans, and the newest scan per tracking number computed by SQL Server (`GroupBy(...).Select(g => g.OrderByDescending(s => s.ScannedAtUtc).First())`, translated to `ROW_NUMBER() OVER (PARTITION BY …)`). The detail endpoint still loads the full history because it shows it. The unused `GetAllAsync` (every row, every scan) was deleted.

**Regression test.** `tests/ApexPost.Api.IntegrationTests/Week6SecurityEndpointTests.cs` → `ListShipments_LatestScanIsTheNewestOne_WithoutLoadingEveryScan` (two scans, list shows the newer one). The existing Week 5 list/paging tests stay green.

---

## Investigation 3 – memory dump: leak and hung threads (reproduced on purpose)

The lab allows a deliberate reproduction. Two clearly labelled, **Development-only** endpoints exist for this
(`src/ApexPost.Api/Diagnostics/FaultScenarios.cs`), mapped only when `ASPNETCORE_ENVIRONMENT=Development` **and**
`Diagnostics:EnableFaultScenarios=true` (default `false`):

| Endpoint | Scenario |
|---|---|
| `POST /dev/diagnostics/replay-cache/unbounded` | **Leak**: each call parks a 256 KB buffer in a static `ConcurrentDictionary` that is never trimmed. |
| `POST /dev/diagnostics/replay-cache/bounded` | Same load with the fix (`BoundedReplayCache`, capacity 64, oldest evicted first). |
| `GET /dev/diagnostics/sync-over-async` | **Hung threads**: blocks a thread-pool thread on `.Result` for 5 s. |
| `GET /dev/diagnostics/async` | Same work awaited. |

**Symptom.** (leak) `dotnet-counters monitor -p <pid> System.Runtime` shows *GC Heap Size* and *Gen 2 size* climbing on every call and never coming back after a GC. (hang) Under 60 parallel requests the API stops answering even `/health` for several seconds; *ThreadPool Queue Length* grows and *ThreadPool Thread Count* climbs slowly.

**Hypothesis.** (leak) Something rooted for the life of the process holds the buffers. (hang) Thread-pool starvation from blocking waits.

**Tools and commands.**
```powershell
$env:Diagnostics__EnableFaultScenarios = "true"
dotnet run --project src/ApexPost.Api --launch-profile ApexPost.Api
dotnet-counters monitor -n ApexPost.Api System.Runtime          # second terminal
./tools/week6/dump-investigation.ps1 -Scenario leak              # load + dotnet-dump collect to %TEMP%
dotnet-dump analyze <dump path>
> dumpheap -stat
> dumpheap -type System.Byte[] -min 200000
> gcroot <address>
./tools/week6/dump-investigation.ps1 -Scenario hang
> threadpool
> clrstack -all
```
(Visual Studio alternative: *Debug → Open dump file → Debug Managed Memory* for the leak, *Parallel Stacks* for the hang.)

**Evidence** (paste the text output; screenshots `docs/week6/debug-07-counters.png`, `debug-08-dumpheap-stat.png`, `debug-09-gcroot.png`, `debug-10-clrstack-hang.png`):
```text
dumpheap -stat (top lines, System.Byte[] count and total size):
TO FILL

gcroot <one 262,168-byte array>:
TO FILL   (expected chain: static field -> ConcurrentDictionary<string, byte[]> -> ... -> System.Byte[] in UnboundedReplayCache)

threadpool / clrstack (hang):
TO FILL   (expected: many worker threads in Task.Wait / TaskAwaiter.GetResult under FaultScenarios.<>c...)
```

**Root cause.** (leak) A static dictionary is a GC root for the whole process; entries are added per request and never removed, so memory grows linearly with traffic. (hang) `.Result` blocks a pool thread for the whole wait; with enough concurrent requests every pool thread is blocked and new work (including health checks) queues.

**Fix.** Caches are bounded (`BoundedReplayCache`: fixed capacity, FIFO eviction, registered as a singleton – a size-limited `MemoryCache` is the production equivalent) and async code is awaited end to end. The leaking and blocking variants exist only behind the dev flag so the exercise can be repeated; production code paths do not use them. Re-run with `-Scenario fixed`: GC heap stays flat (evidence: TO FILL).

**Regression test.** `tests/ApexPost.UnitTests/Api/Week6RefactorTests.cs` → `BoundedReplayCache_ManyAdds_NeverExceedsCapacity` (1 000 adds, capacity 8 → count 8).

**What was committed.** Screenshots and the text output above only. No `.dmp` files (checked with `git status` before committing; `*.dmp`, `*.dump`, `dump_*`, `core_*` are git-ignored).
