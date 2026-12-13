# Week 6 – Mobile (Courier Client) Security

Following the trainer's guidance for this cohort, the courier "mobile app" is the .NET console client
`ApexPost.Courier` (+ `ApexPost.Courier.Offline`, Couchbase Lite). Each control below names the MAUI
equivalent it stands in for, so the same review applies to a MAUI build.

## 1. Data on the device

| Data | Where | Protection | MAUI equivalent |
|---|---|---|---|
| Access token (JWT) | `token.bin` in the courier data folder | Encrypted with ASP.NET Core Data Protection; key ring protected with **DPAPI** on Windows (`ProtectedTokenStore`, Week 4). Never in settings/preferences, never logged. Tampered/undecryptable file → treated as logged out. | `SecureStorage` (Keychain / Android Keystore) |
| Data Protection key ring | `keys/` in the courier data folder | DPAPI (current user) on Windows; file-system ACL of the user profile elsewhere. Git-ignored. | Keystore-backed key |
| Offline scans | Couchbase Lite DB `apexpost_courier` | **Week 6 fix (A-06):** Couchbase Lite *Community* Edition has no database encryption, and Delivered scans hold the recipient's name/signature in `Notes`. `Notes` is now encrypted per field (`DataProtectionFieldProtector`, prefix `dp1:`), so the database file holds no readable personal data. Tracking number, location, courier ID, type and time stay in clear: they are needed for SQL++ queries/indexes and are operational, not personal. | Couchbase Lite *Enterprise* database encryption key from SecureStorage, or the same field-level approach |
| Synced scans | same DB, status `Synced` | Kept for the courier's history screen. (Improvement, not done: purge Synced scans after N days.) | same |
| Logs | console only (`Logging:LogLevel`) | No token, no notes, no recipient data is logged; tracking numbers and scan IDs only. | `ILogger` → no file sink on device |

Legacy plaintext notes written before the fix are still readable (no prefix) and are re-written encrypted the next time the scan is saved.
If the key ring is lost (reinstall), notes show `[unreadable on this device]`; the scan can still sync.

## 2. Transport

- HTTPS only: `ApexApiOptions.ResolveBaseUrl` rejects `http://` (unit-tested), including the Android-emulator URL `https://10.0.2.2:7001`.
- Certificate validation is on. `ApexApi:AllowUntrustedDevelopmentCertificate` exists for the Android emulator but is `false` by default, and even when set it relaxes validation only for loopback hosts and `10.0.2.2`; every other host is validated normally.
- Every request carries the bearer token through `AuthHeaderHandler`; 401 → token cleared, session-expired message, scans stay Pending.
- MAUI: Android `network_security_config` with `cleartextTrafficPermitted="false"`; iOS ATS on (no exceptions).

## 3. Authorisation the device cannot bypass

The client only stamps its own `courierId` (read from the token) on scans; the API enforces it again (`CourierOwnership` → 403) and, since Week 6, also hides other couriers' scans on read (`ScanVisibility`, finding B-03). A modified client cannot read or write another courier's data.

## 4. Resilience vs. safety

Uploads are idempotent (`scan::{Guid}` IDs), so retries after timeouts never duplicate data. Week 6 fixed a data-loss bug where a sync with more than 100 scans for one shipment marked them all Failed (DEBUGGING-LOG.md, investigation 1).

## 5. Checklist (OWASP MASVS-style)

| Area | Control | Status |
|---|---|---|
| STORAGE-1 | No credentials or personal data in plain text on the device | ✅ token + notes encrypted |
| STORAGE-2 | No sensitive data in logs | ✅ |
| CRYPTO-1 | Platform key storage, no hard-coded keys | ✅ Data Protection + DPAPI |
| NETWORK-1 | TLS only, certificate validation on | ✅ |
| AUTH-1 | Server-side authorisation for every action | ✅ |
| AUTH-2 | Session expiry handled; token removed on 401 | ✅ |
| PLATFORM | Root/jailbreak detection, screenshot blocking | ➖ not applicable to the console client; would be added to a MAUI build |

Tests: `FieldProtectionTests`, `AuthHeaderHandlerTests`, `ApiClientAndUploaderTests.ResolveBaseUrl_PlatformSetting_PicksUrlAndRejectsHttp`, `UploadBatchLimitTests`.
