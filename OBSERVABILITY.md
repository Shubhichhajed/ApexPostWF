# Week 6 A5 – Logging and Telemetry

Shared implementation: `src/ApexPost.Observability` (used by `ApexPost.Api`, `ApexPost.Admin` and `ApexPost.Web`).

```csharp
builder.AddApexPostObservability("ApexPost.Api", [ApiTelemetry.SourceName], [ApiTelemetry.MeterName]);
...
app.UseApexPostRequestLogging();   // correlation ID + one structured event per request
app.UseAuthentication();
app.UseApexPostUserLogContext();   // UserId / CourierId (opaque IDs) for everything logged after auth
```

## 1. Logging conventions (Serilog)

| Convention | How it is enforced |
|---|---|
| **Message templates, never string interpolation** | `logger.LogInformation("Shipment {TrackingNumber} moved from {PreviousStatus} to {Status}", …)`. Every Week 6 log call uses named holes; properties are stored separately and queryable in Seq / App Insights. (Sonar rule `S2629`/CA2254 would flag interpolation.) |
| Property names | PascalCase, stable, the same name for the same thing everywhere: `TrackingNumber`, `ScanId`, `StaffId`, `StatusCode`, `CorrelationId`. |
| Levels | `Debug` diagnostic detail (Development only) · `Information` business events (created, status changed, sign-in succeeded, upload counts) · `Warning` rejected requests (4xx), failed sign-in, undecryptable field · `Error` unhandled exceptions / 5xx. |
| **Enrichers** | `FromLogContext`, `WithMachineName`, `WithEnvironmentName`, `WithThreadId`, `Application` (service name), `TraceId`/`SpanId` (`ActivityTraceEnricher`), `CorrelationId` (`CorrelationIdMiddleware`), `UserId` = JWT `sub` (staff ID or courier subject – an opaque ID, never a name/email), `CourierId` for courier tokens. The masking enricher is always last. |
| **`UseSerilogRequestLogging`** | One event per request: `HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed} ms` plus `UserId`, `CourierId`, `EndpointName`. Level: Verbose for `/health`, Warning for 4xx, Error for 5xx/exceptions (`GetRequestLogLevel`, tested). The framework's own per-request noise is turned down with `Microsoft.AspNetCore: Warning`. |
| **Minimum levels and overrides in configuration** | `Serilog:MinimumLevel` in `appsettings.json` (Information; `Microsoft`, `Microsoft.AspNetCore`, `Microsoft.EntityFrameworkCore`, `System.Net.Http.HttpClient` at Warning) and `appsettings.Development.json` (Debug; EF `Database.Command` at Information to see SQL while developing). Changing a level needs no rebuild. |
| **Sinks (≥ 2)** | Console (human template with CorrelationId/TraceId/UserId) · rolling **file** in compact JSON (CLEF) `logs/apexpost-api-YYYYMMDD.json`, daily, 10 MB roll, 7 files kept, folder git-ignored · **Seq** in Development (`http://localhost:5341`, `docker compose -f docker-compose.week6.yml up -d seq`) · Application Insights / OTLP through the OpenTelemetry logger provider when configured. |
| Correlation | `X-Correlation-Id` is accepted only if it matches `^[A-Za-z0-9._-]{1,64}$` (no CR/LF → no log injection), otherwise the W3C trace ID is used, so in practice **CorrelationId = TraceId**. Returned on every response. |

Configuration excerpt (`src/ApexPost.Api/appsettings.json`):
```json
"Serilog": {
  "Using": [ "Serilog.Sinks.Console", "Serilog.Sinks.File", "Serilog.Sinks.Seq" ],
  "MinimumLevel": { "Default": "Information",
    "Override": { "Microsoft": "Warning", "Microsoft.AspNetCore": "Warning", "Microsoft.Hosting.Lifetime": "Information",
                  "Microsoft.EntityFrameworkCore": "Warning", "Microsoft.EntityFrameworkCore.Database.Command": "Warning",
                  "System.Net.Http.HttpClient": "Warning" } },
  "WriteTo": [
    { "Name": "Console", "Args": { "outputTemplate": "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {{CorrelationId={CorrelationId} TraceId={TraceId} UserId={UserId}}} <{SourceContext}>{NewLine}{Exception}" } },
    { "Name": "File", "Args": { "path": "logs/apexpost-api-.json", "rollingInterval": "Day", "retainedFileCountLimit": 7,
        "fileSizeLimitBytes": 10485760, "rollOnFileSizeLimit": true,
        "formatter": "Serilog.Formatting.Compact.CompactJsonFormatter, Serilog.Formatting.Compact" } } ]
}
```

## 2. What is never logged

| Never logged | Guard 1: we do not pass it | Guard 2: masked if someone does |
|---|---|---|
| JWTs, `Authorization` headers, cookies | request logging records no headers; `AuthHeaderHandler`/admin session never log tokens | any `eyJ…` JWT and `Bearer …` text is redacted in every string property |
| Passwords | login logs only the outcome and, on success, the staff ID | properties named `*password*`/`*passwd*` → `***` |
| API keys, signing keys, connection strings | partner middleware logs the path only; config is never logged | names `*apikey*`, `*api-key*`, `*secret*`, `*signingkey*`, `*connectionstring*` → `***`; `password=…`/`pwd=…`/`apikey=…` pairs inside text → `***` |
| Personal data (recipient name, phone, address, email, delivery signature in notes) | shipment events log the tracking number only; sign-in never logs the email | names containing `recipient`, `phone`, `email`, `address`, `signature`, `notes` → `***`, including inside destructured objects (`{@Request}`) |
| Query strings, request bodies, client IP addresses | not included by `UseSerilogRequestLogging`'s enrichment | – |

Implementation: `SensitiveDataMaskingEnricher` (`src/ApexPost.Observability/Logging`) walks every property, including structures, sequences and dictionaries, and replaces values before any sink sees the event. Because the OpenTelemetry/App Insights logger provider receives events from Serilog (`writeToProviders: true`), the same masking applies to telemetry logs.

**Proof** – `tests/ApexPost.UnitTests/Observability/SensitiveDataMaskingTests.cs`:
- `Log_SensitivePropertyNames_AreMasked` – email, password and API key passed by mistake are not in the rendered message.
- `Log_DestructuredObject_MasksNestedPersonalData` – `{@Request}` keeps `TrackingNumber`, masks `Recipient` and `RecipientPhone`.
- `Log_JwtOrSecretInsideFreeText_IsRedacted` – a JWT and `Password=…` inside an exception-like string are removed.
- `Log_OrdinaryProperties_AreUnchanged` – no over-masking of business IDs.

Log sample: paste 3–4 lines from `logs/apexpost-api-*.json` after a sign-in, a create and a failed sign-in (`docs/week6/obs-01-structured-log.png` from Seq showing the properties panel). Expected shape:
```json
{"@t":"…","@mt":"Staff {StaffId} signed in with API role {Role}","StaffId":"<guid>","Role":"Admin","SourceContext":"ApexPost.Api.Security.StaffLoginService","CorrelationId":"<trace id>","TraceId":"<trace id>","SpanId":"…","UserId":"anonymous","MachineName":"…","EnvironmentName":"Development","ThreadId":12,"Application":"ApexPost.Api"}
```

## 3. Telemetry: Application Insights (via OpenTelemetry)

Chosen option: **Application Insights through its connection string**, using the Azure Monitor OpenTelemetry distro (`Azure.Monitor.OpenTelemetry.AspNetCore`). The same code can export to a local OTLP collector (Jaeger) when no connection string is set, so the trace can also be shown without an Azure subscription.

| Setting | Where | Effect |
|---|---|---|
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | environment variable or user-secrets (`dotnet user-secrets set "APPLICATIONINSIGHTS_CONNECTION_STRING" "InstrumentationKey=…;IngestionEndpoint=…"`) – **never in appsettings** | `UseAzureMonitor()`: requests, dependencies (**SQL** and **HTTP**), exceptions, logs, metrics → Application Insights |
| `OpenTelemetry:OtlpEndpoint` | appsettings (empty) / environment, e.g. `http://localhost:4317` | traces + metrics to Jaeger (`docker compose -f docker-compose.week6.yml up -d jaeger`, UI http://localhost:16686) |

| Signal | Source |
|---|---|
| Requests | ASP.NET Core instrumentation (`/health` filtered out) |
| Dependencies – SQL | SqlClient instrumentation (EF Core → Microsoft.Data.SqlClient) |
| Dependencies – HTTP | HttpClient instrumentation (Admin → API calls; courier → API) |
| Exceptions | recorded on the request span; logged by `GlobalExceptionHandler` |
| **Custom metrics** | Meter `ApexPost.Api`: `apexpost.scans.uploaded` (counter, tag `outcome` = accepted / duplicate / rejected), `apexpost.scans.batch_size` (histogram, **scans uploaded per batch**), `apexpost.auth.logins` (counter, tag `outcome`) – `src/ApexPost.Api/Telemetry/ApiTelemetry.cs` |
| **Custom span** | `ActivitySource("ApexPost.Api")` → span `ScanUpload.Process` with tags `apexpost.tracking_number`, `apexpost.scans.received/accepted/duplicates/rejected` (no personal data) – `ShipmentService.UploadScansAsync` |

App Insights queries for the screenshots:
```kusto
// metric
customMetrics | where name == "apexpost.scans.batch_size" | summarize avg(value), max(value) by bin(timestamp, 5m)
// one end-to-end trace (paste the trace id from a log line)
union requests, dependencies, traces | where operation_Id == "<trace id>" | order by timestamp asc
```

## 4. Distributed trace: Admin panel → API → SQL

1. Start Jaeger (or set the App Insights connection string) and run **both** `ApexPost.Api` and `ApexPost.Admin` with the same exporter setting.
2. Sign in to the admin panel and open a shipment.
3. The admin panel's HttpClient sends a **W3C `traceparent`** header automatically (`00-<trace-id>-<span-id>-01`). Capture it in Burp Proxy history (`docs/week6/obs-02-traceparent.png`).
4. In Jaeger / App Insights *Transaction search → End-to-end transaction*, open that trace: `ApexPost.Admin` `GET` (HttpClient span; the page itself runs over the Blazor circuit, so the client span is the root) → `ApexPost.Api GET api/v2/shipments/{trackingNumber}` → SQL `ApexPostDb` dependencies (`docs/week6/obs-03-trace.png`).
5. For the custom span, run the courier console (or `seed-scan-load.ps1`) to upload scans: the API trace contains `ScanUpload.Process` under `POST api/v2/shipments/{trackingNumber}/scans`, with its tags (`docs/week6/obs-04-custom-span.png`).
6. Show the same trace ID in the logs: search Seq for `TraceId = '<trace id>'` (or `CorrelationId`), the API and Admin events both appear (`docs/week6/obs-05-logs-same-traceid.png`). The API also returns it as `X-Correlation-Id`.
7. Metric: `apexpost.scans.batch_size` in App Insights *Metrics* (custom metrics namespace), or locally with `dotnet-counters monitor -n ApexPost.Api --counters ApexPost.Api` while scans are uploaded (`docs/week6/obs-06-metric.png`).

Evidence checklist: TO FILL with the screenshot files above.
