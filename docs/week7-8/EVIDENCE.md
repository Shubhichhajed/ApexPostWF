# Week 7–8 MAUI evidence status

## Captured

- `windows-login-light.png` — captured from the running Windows MAUI app on the local desktop using the light theme.

## Android packages built

Both Android Debug APK variants were built and their package metadata was verified (`com.apexpost.branch`, version `1.0`):

- `src/ApexPost.Branch/bin/Debug/net10.0-android36.0/android-arm64/com.apexpost.branch.apk`
- `src/ApexPost.Branch/bin/Debug/net10.0-android36.0/android-x64/com.apexpost.branch.apk`

The Android 36 emulator and Google APIs system image were installed and an AVD was created. Deployment did not complete: no physical device is connected, and Windows could not start the emulator because the system commit limit had less free commit than the emulator's minimum guest RAM requirement (2.0 GB for Android 11 and 2.5 GB for Android 16). The APKs are built but have not been installed or run on Android.

## Not captured

The remaining required evidence is still outstanding:

- Windows: dashboard, shipments, details Overview, details Scans, create/edit, and settings in light and dark themes.
- Android: required screens in light and dark themes.
- Live API scenarios: HTTP 400 field validation, HTTP 409 conflict, HTTP 403 authorization, and expired authenticated session.

The Windows target builds and the local API health endpoint responds with HTTP 200. No screenshots were fabricated for unavailable platforms or scenarios. Free system commit or connect an Android device, then install the corresponding APK and capture the remaining evidence here.
