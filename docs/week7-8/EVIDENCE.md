# Week 7–8 MAUI evidence status

## Verification and genuine Windows captures

Verified on 22 December 2026 against the local API and running Windows MAUI app:

- The Windows target builds and the app starts. API `/health` returned HTTP 200 (`Healthy`); staff sign-in returned HTTP 200.
- The dashboard initially requested `pageSize=100`, above the API's maximum of 50. It now requests 50; the live dashboard displayed shipment counts without the validation error.
- Theme selection is saved in app preferences and applied when the app starts.
- After the dependency updates, all 458 tests passed across six test assemblies. The NuGet vulnerability audit reported no vulnerable packages in the solution.
- `windows-login-live.png` and `windows-login-light.png` show the running Windows app's login screen.

The following screens were captured from the running Windows app in both themes:

| Screen | Light | Dark |
|---|---|---|
| Dashboard | `windows-dashboard-light.png` | `windows-dashboard-dark.png` |
| Shipments | `windows-shipments-light.png` | `windows-shipments-dark.png` |
| Shipment details — Overview | `windows-details-overview-light.png` | `windows-details-overview-dark.png` |
| Shipment details — Scans | `windows-details-scans-light.png` | `windows-details-scans-dark.png` |
| Create shipment | `windows-create-shipment-light.png` | `windows-create-shipment-dark.png` |
| Edit shipment | `windows-edit-shipment-light.png` | `windows-edit-shipment-dark.png` |
| Settings | `windows-settings-light.png` | `windows-settings-dark.png` |

Live app error scenarios captured from the Windows app:

- `windows-validation-400.png` — invalid recipient phone submitted to the API; the app displayed its validation error.
- `windows-conflict-409.png` — attempted to create a shipment using an existing tracking number; the API conflict message appeared in the app.

Additional API checks (responses verified, but not captured as app screenshots): a Development Courier token received HTTP 403 Forbidden when posting a shipment; a one-minute Development Admin token received HTTP 401 Unauthorized after 95 seconds (including the configured clock-skew window). `Windows1.png`–`Windows7.png` and the two pre-existing Android images are retained; their individual scenarios were not re-captured or reclassified here.

## Android packages built

Both Android Debug APK variants were built and their package metadata was verified (`com.apexpost.branch`, version `1.0`):

- `src/ApexPost.Branch/bin/Debug/net10.0-android36.0/android-arm64/com.apexpost.branch.apk`
- `src/ApexPost.Branch/bin/Debug/net10.0-android36.0/android-x64/com.apexpost.branch.apk`

The Android 36 emulator and Google APIs system image are installed. The Android x64 APK was built and installed successfully on the emulator. However, both graphical and headless emulator attempts repeatedly produced Android System UI/Pixel Launcher "isn't responding" dialogs. The app could not be reliably driven or captured; no new Android screenshots are claimed. The AVD was stopped after these attempts.

## Still outstanding

- Android: genuine screenshots of the required screens in light and dark themes; the emulator must be responsive or a physical device connected.
- App-level 403 and expired-session screenshots: the API responses were verified directly, but the matching error states were not driven through the MAUI UI.
- A dark-theme login screenshot.

Existing Android screenshots and `Windows1.png`–`Windows7.png` are preserved, but are not counted as newly verified scenario evidence. No screenshot has been fabricated or substituted for a real app state.
