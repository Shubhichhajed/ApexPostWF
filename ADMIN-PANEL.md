# Week 6 Part B – ApexPost Admin Panel

`src/ApexPost.Admin` – a frontend-only Blazor Web App (interactive server rendering) whose **only backend is
ApexPost.Api v2**, called through the NSwag-generated typed client from Week 4 (`ApexPost.Client`).
Run instructions: README section 9. Screens: `docs/week6/admin-*.png`.

## 1. What it does

| Area | Pages / components | API operations (generated client) |
|---|---|---|
| Sign-in / sign-out | `/login` (static SSR form), *Sign out* button (POST `/account/logout`) | `LoginAsync` → `POST /api/v2/auth/login` |
| Dashboard | `/` – total and per-status counts (links to filtered lists), latest 5 shipments | `ListShipmentsV2Async` (7 calls in parallel, reading `total`) |
| **List** | `/shipments` – status and city filters, page through results, "go to tracking number", latest scan column; filters and page live in the URL | `ListShipmentsV2Async(page, pageSize, status, city)` |
| **Details** | `/shipments/{tn}` – shipment, recipient, status actions, **scan history** | `GetShipmentV2Async`, `GetScanHistoryV2Async` |
| **Create** | `/shipments/new` | `CreateShipmentV2Async` |
| **Update** | `/shipments/{tn}/edit` (details), status buttons on the details page (next allowed status only) | `UpdateShipmentV2Async`, `UpdateShipmentStatusV2Async` |
| **Delete** | Delete button → confirmation dialog on the details page | `DeleteShipmentV2Async` |
| Read-only scans | scan history table on the details page (scans are uploaded by couriers, not created here) | `GetScanHistoryV2Async` |

Every resource the v2 API exposes to staff is covered: shipments (C, R list + details, U details + status, D) and scans (R). Scan upload is a courier operation (`courierId` must match the token) and the partner endpoint uses an API key, so neither belongs in an admin UI.

## 2. Structure

```
src/ApexPost.Admin
├─ Program.cs                       composition root: Serilog/OTel, Blazor, cookie auth, named HttpClient
├─ Components
│  ├─ App.razor, Routes.razor       render mode per page; AuthorizeRouteView → RedirectToLogin
│  ├─ ApiPageBase.cs                base class: TryApiAsync → ApiError, 401 → sign-in, Busy flag, read-only check
│  ├─ Layout/                       MainLayout (user, role, read-only pill, sign out), NavMenu, AuthLayout
│  ├─ Pages/                        Login, Home (dashboard), NotFound, Error
│  │  └─ Shipments/                 ShipmentList, ShipmentDetails, ShipmentCreate, ShipmentEdit
│  └─ Shared/                       ApiErrorAlert, ShipmentForm, ServerValidation, StatusBadge, Pager, ConfirmDialog, RedirectToLogin
├─ Services
│  ├─ ApexApiSession.cs             hands out IApexPostClient with the user's bearer token (expiry checked first)
│  ├─ ShipmentAdminClient.cs        page-facing operations over the generated client; form model → request DTO
│  ├─ ApiError.cs                   ApiError + ApiErrorMapper (ValidationProblemDetails / ProblemDetails / raw / network)
│  ├─ AdminSignInService.cs         login call + cookie sign-in, failure messages
│  ├─ ShipmentFormModel.cs          form rules mirroring the API; ShipmentStatusFlow (allowed transitions)
│  └─ LoginRedirect.cs, ApexApiOptions.cs
└─ Security
   ├─ SessionClaims.cs              principal from LoginResponse; token/expiry claims; read-only role
   ├─ AdminCookieEvents.cs          per-request expiry check, reason=expired redirect
   ├─ TokenExpiryAuthenticationStateProvider.cs   circuit-side expiry check every 30 s
   ├─ AdminSecurityHeadersMiddleware.cs           CSP, nosniff, DENY, referrer, permissions
   └─ AccountEndpoints.cs           POST /account/logout (antiforgery-validated)
tests/ApexPost.Admin.Tests          error mapping, session expiry, safe redirects, form rules, paging limits, headers
```

The project references only `ApexPost.Client` and `ApexPost.Observability` – **no** Infrastructure, EF Core or connection string, so direct database access is impossible by construction (B4 "no direct database access").

## 3. Decisions and reasons

| # | Decision | Alternatives considered | Reason |
|---|---|---|---|
| D1 | **Blazor Web App, interactive server**, prerendering off; login page static SSR (`[ExcludeFromInteractiveRouting]`) | WebAssembly; Auto | The JWT stays on the server (never downloaded to the browser, never readable by JavaScript). Server mode reuses the .NET typed client unchanged. Prerendering off so each API call runs once, inside the circuit that has the user's token. The login page must be SSR because only an HTTP request can write the auth cookie. |
| D2 | **Reuse the Week 4 NSwag client** (`IApexPostClient`), wrapped by `ShipmentAdminClient` | Hand-written HttpClient calls | One contract (`contracts/v2.json`) for the courier SDK and the admin panel; typed exceptions (`ApexPostApiException<ProblemDetails>` / `<ValidationProblemDetails>`) give clean error handling. The login operation was added to the contract so it is generated too. |
| D3 | **Plain CSS, no component library** (`wwwroot/app.css`) | MudBlazor, Radzen, Fluent UI, Bootstrap | Eight screens do not need a component library; no third-party JS/CSS means a strict CSP (`script-src 'self'`) works and there is no extra package to keep patched. |
| D4 | **Token in an encrypted, HttpOnly, SameSite=Strict cookie**; cookie lifetime = token expiry, no sliding renewal | `ProtectedSessionStorage`; in-memory only | Survives page reloads, invisible to scripts, cannot outlive the token. A reload after expiry goes to the sign-in page with "session expired". |
| D5 | **Three layers of expiry handling**: cookie `OnValidatePrincipal` (every HTTP request), `TokenExpiryAuthenticationStateProvider` (every 30 s inside a circuit), `ApexApiSession` (before every API call, 30 s skew) and any API **401** | Rely on API 401 only | The user is sent to sign in as soon as the token is unusable, before a form is lost to a failed save. |
| D6 | **API stays the authority** for permissions and rules. Branch managers can sign in (role `Manager`) and browse; change buttons stay visible with a "read-only" notice, and the API's **403** is shown if used | Hide buttons by role | The UI can never grant more than the API allows; showing the 403 path keeps the behaviour honest and testable. Status buttons show only the next allowed status, but a stale page still gets the API's 409. |
| D7 | **One error path** (`ApiPageBase.TryApiAsync` → `ApiErrorMapper` → `ApiErrorAlert`) | try/catch per page | Consistent messages for 400/401/403/404/409/429/5xx, the API's `traceId` shown as a reference, never a stack trace or raw body. |
| D8 | **Field-level server validation** (`ServerValidation` puts `ValidationProblemDetails.errors` on the matching `InputText`) | Only a summary | The user sees the API's message next to the field they must change; a field's server error clears when it is edited. |
| D9 | **Filters and paging in the query string** | Component state | Back/forward and bookmarks work; dashboard cards link to filtered lists. |
| D10 | **New API endpoint `POST /api/v2/auth/login`** against the Week 3 `Staff` table (PBKDF2), Admin→`Admin`, BranchManager→`Manager`, other roles 403; rate limited | Keep `/dev/token` | `/dev/token` is Development-only and takes no password. The admin panel needs a real login against the API's JWT. |
| D11 | **Admin may correct shipment status** (`[Authorize(Roles = "Courier,Admin")]` on PATCH status) | Courier only | Operations asked to manage data without calling the API by hand; transitions are still enforced by `ShipmentStatusRules` (409 otherwise). |

## 4. Error handling and UX (B3)

| API response | What the user sees |
|---|---|
| 400 `ValidationProblemDetails` | "Please correct the highlighted fields." + each message under its field (unmatched keys listed in the alert); nothing saved |
| 401 (or token expired locally) | redirected to `/login?reason=expired&ReturnUrl=…`, banner "Your session has expired", returns to the same page after sign-in |
| 403 | "Not allowed" + "Your role can view data but not change it" (Manager), or on sign-in "This account is not allowed to use the admin panel" |
| 404 | "Shipment not found" + the API's detail + *Back to shipments* |
| 409 | the API's rule text (e.g. "Shipment details can only be replaced while status is Created.", duplicate tracking number, invalid transition) + *Reload latest data* |
| 429 | "Too many sign-in attempts. Wait a minute and try again." |
| 5xx | "Server error" + reference (`traceId`) + *Try again*; no detail outside Development (API rule) |
| API down / timeout | "The API is unreachable" / "did not respond in time" with what to check |

Other UX: busy state disables buttons and shows "Saving…"; confirmation before delete; success banners ("Shipment created", "Changes saved", "The shipment was deleted"); status badges with colours; responsive layout; `<label for>` on every input; focus moves to the page heading after navigation.

## 5. Security of the panel

CSP (`default-src 'self'; script-src 'self'; frame-ancestors 'none'; …`), `nosniff`, `X-Frame-Options: DENY`, HSTS outside Development, antiforgery on login and logout forms, open-redirect-safe `ReturnUrl`, no `MarkupString` (all API text is HTML-encoded), Kestrel `Server` header off, Serilog masking (the email and password are never logged; sign-in logs only the outcome). See SECURITY-FINDINGS.md B-10/B-11.

## 6. Tests

`tests/ApexPost.Admin.Tests`: `ApiErrorMapperTests` (every error shape, field-key normalisation, which exceptions are handled), `SessionAndRedirectTests` (principal contents, expiry with skew, read-only role, open-redirect cases, sign-in messages, headers), `FormAndQueryTests` (form rules match the API, edit mapping, allowed transitions, paging clamped to the API's 1–50).
API side: `StaffLoginAndTokenTests`, `Week6SecurityEndpointTests` (login 200/401/403/400, Manager 403, Admin status correction).
