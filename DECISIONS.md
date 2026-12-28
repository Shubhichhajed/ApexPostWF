# Week 9 — Design Decisions (D1–D8)

## D1 — Barcode library

**Options considered**

* `ZXing.Net.Maui.Controls`
* `BarcodeScanning.Native.Maui` (with `QRCoder` for label generation)

**Choice**

I selected `ZXing.Net.Maui.Controls`. It is the scanner control referenced by the Branch app project and used by `ScannerPage` through `CameraBarcodeReaderView`. The same library is used to check whether camera scanning is supported. The app uses manual tracking-number entry as a fallback when the camera scanner is unavailable.

**Measurements to collect**

|Test|ZXing result on my device|Test conditions|
|-|-:|-|
|Average decode time — phone screen|TO MEASURE (ms)|Scan the same on-screen QR/barcode 10 times; record each result and calculate the average|
|Average decode time — printed label|TO MEASURE (ms)|Scan the same printed label 10 times at a consistent distance|
|Successful scans|TO MEASURE (/10)|Record successful reads for screen and paper separately|
|Windows scanner behavior|TO MEASURE|Confirm camera preview is unavailable and manual entry works|

**Trade-off accepted**

Using one library keeps scanning and label-generation dependencies within the lab's allowed package list and gives the app one scanner implementation. Actual decode speed and reliability still depend on the phone camera, lighting, barcode size and print quality. Windows does not use the camera scanner in this implementation, so manual entry is the fallback.

**What I would change with more time**

I would repeat the test on more than one Android device and compare QR and Code 128 results at different distances and lighting levels before deciding whether any scanner settings need tuning.

\---

## D2 — Photo quality versus file size

**Options considered**

* Keep the captured photo at the size/quality returned by `MediaPicker`.
* Resize or compress the photo before saving to reduce local storage use.

**Choice**

The current implementation keeps the captured photo without an additional resize/compression step. `DeviceFeaturesService.CapturePhotoAsync` copies the selected camera photo into the app's private `AppDataDirectory/intake-photos` folder and returns the saved path. The intake record stores that local path. There is no photo-upload endpoint in the ApexPost API, so the photo remains on the device.

**Measurements to collect**

|Test|Result on my device|
|-|-:|
|Original captured photo size — sample 1|TO MEASURE (KB/MB)|
|Original captured photo size — sample 2|TO MEASURE (KB/MB)|
|Original captured photo size — sample 3|TO MEASURE (KB/MB)|
|Average photo size|TO MEASURE (KB/MB)|
|Time to capture and save a photo|TO MEASURE (seconds)|
|Visual quality after saving|TO MEASURE (describe whether label/parcel details remain readable)|

**Trade-off accepted**

Keeping the original captured image avoids adding a compression step that could make parcel-condition evidence harder to inspect. The trade-off is higher local storage consumption. The app currently does not implement automatic retention or cleanup of older intake photos; this is a known limitation.

**What I would change with more time**

I would add configurable image resizing/compression and compare the resulting file size and readability against the original photo before choosing a default quality level. I would also add a retention policy for old local evidence.

\---

## D3 — GPS accuracy versus speed

**Options considered**

* Medium accuracy, which is expected to return a location more quickly while using less device effort.
* High accuracy, which may take longer and use more device resources but can provide a more precise fix.

**Choice**

The current implementation requests `GeolocationAccuracy.Medium` by default when the user marks an intake as received or opens the branch finder. `DeviceFeaturesService` gives the location request a 12-second desired timeout and applies a 15-second cancellation timeout. The location result is stored with its latitude, longitude, accuracy and timestamp when available.

**Measurements to collect**

|Test|Medium accuracy|High accuracy|
|-|-:|-:|
|Time to obtain a location — attempt 1|TO MEASURE (seconds)|TO MEASURE (seconds)|
|Time to obtain a location — attempt 2|TO MEASURE (seconds)|TO MEASURE (seconds)|
|Time to obtain a location — attempt 3|TO MEASURE (seconds)|TO MEASURE (seconds)|
|Average time|TO MEASURE (seconds)|TO MEASURE (seconds)|
|Reported horizontal accuracy|TO MEASURE (metres)|TO MEASURE (metres)|
|Successful fixes|TO MEASURE (/3)|TO MEASURE (/3)|

**Trade-off accepted**

Medium accuracy is the implementation default because counter intake should not keep the staff member waiting unnecessarily. The app still records the reported accuracy and time so that the user can judge the quality of the location evidence. If the measured accuracy is not adequate for the branch workflow, the requested accuracy should be reconsidered.

**What I would change with more time**

I would test both accuracy settings outdoors and indoors at the same locations, repeat the tests at different times, and choose the setting using the measured time and accuracy rather than assuming one is always better.

\---

## D4 — Permission timing and denial behavior

**Options considered**

* Request camera and location permissions at first app launch.
* Request each permission just in time, immediately before the feature needs it.

**Choice**

The app requests permissions just in time. Camera permission is requested when the scanner is opened or when the user takes/retakes an intake photo. Location permission is requested when the user marks an intake as received or opens the branch finder. The helper first checks the current permission status, explains why access is needed, and then calls `Permissions.RequestAsync`. If access is denied, the app explains that the feature can be skipped and offers an Open settings action.

**Measurements to collect**

|Scenario|Observed result on my Android device|
|-|-|
|Fresh install — launch without opening scanner/intake/finder|TO MEASURE (confirm no camera/location prompt appears)|
|Open scanner and grant camera permission|TO MEASURE|
|Capture an intake photo and grant camera permission|TO MEASURE|
|Mark received and grant location permission|TO MEASURE|
|Deny camera permission|TO MEASURE (message and fallback)|
|Deny location permission|TO MEASURE (message and fallback)|
|Deny again / permission already denied|TO MEASURE (verify Open settings action)|

**Trade-off accepted**

Just-in-time prompts explain the feature that needs access and avoid asking for permissions unrelated to the user's current action. The trade-off is that the first use of a feature includes an extra permission step. The current shared helper directs denied users to app settings; the actual permanently-denied behavior should be confirmed on the target Android version.

**What I would change with more time**

I would test the full allow, deny, deny-again and settings-return flows on the target Android versions and improve the message based on the exact permission state reported by the platform.

\---

## D5 — CSV import validation and API error handling

**Options considered**

* Stop the entire import when one row is invalid or the API rejects a row.
* Validate rows before import, skip invalid rows, and continue importing the remaining valid rows while displaying each API error beside its row.

**Choice**

The current implementation uses row-level validation and continues with other valid rows. It requires the `TrackingNumber`, `Weight`, `RecipientName`, `RecipientPhone`, `RecipientAddress` and `RecipientCity` headers. It validates the `APX-` plus eight-digit tracking-number format, positive weight, required name/address/city fields and duplicate tracking numbers within the selected file. The preview is limited to 100 data rows. Valid rows are created individually through the API. A 400 or 409 response is shown against the affected row; completed rows are retained if the user cancels.

**Measurements to collect**

|Test|Result from my CSV/API run|
|-|-:|
|Number of data rows in test CSV|TO MEASURE|
|Valid rows identified in preview|TO MEASURE|
|Invalid rows identified in preview|TO MEASURE|
|Duplicate rows detected locally|TO MEASURE|
|Rows successfully created by API|TO MEASURE|
|API 400 responses|TO MEASURE|
|API 409 responses|TO MEASURE|
|Total import duration|TO MEASURE (seconds)|
|Cancellation test — rows completed before cancel|TO MEASURE|

**Trade-off accepted**

Continuing row by row means one invalid record does not block the rest of the batch, and the user can see the reason for each failure. The trade-off is that the operation is not an atomic bulk transaction: some shipments may be created even if later rows fail or the user cancels. The current preview limit is 100 rows and API requests are made individually.

**What I would change with more time**

I would add a clearer final reconciliation summary, test a larger CSV near the row limit, and verify that a known existing tracking number produces the expected 409 response against the exact API environment used for assessment.

\---

## D6 — Passing an object versus passing an ID during Shell navigation

**Options considered**

* Pass the complete model object through Shell navigation for every page.
* Pass a stable identifier in the route and reload the authoritative data from the API.
* Pass a short-lived object only when the receiving page needs the completed in-memory workflow state.

**Choice**

The app uses tracking numbers as route query parameters for shipment details, edit and label navigation. Those pages can reload the shipment through the data service, so the route carries the identifier rather than a potentially stale copy of the shipment. For the dispatch bag, the app passes a `DispatchBag` object through `ShellNavigationQueryParameters` to the bag summary because it contains the completed scan session, its items and its timing information. The scanner returns a scan result to the previous page through navigation parameters.

**Measurements / verification to record**

|Verification|Result on my device|
|-|-|
|Open shipment details from a tracking-number route|TO VERIFY|
|Edit page reloads the shipment using the tracking number|TO VERIFY|
|Label page reloads the shipment using the tracking number|TO VERIFY|
|Dispatch bag summary receives all scanned items|TO VERIFY|
|Scanner returns the scanned value to the calling page|TO VERIFY|
|Back navigation returns to the expected page|TO VERIFY|

**Trade-off accepted**

Passing IDs keeps shipment navigation small and lets the API remain the source of truth. Passing the bag object avoids reconstructing a completed local scan session after closing the bag. The trade-off is that object-based navigation is suitable only for this short-lived in-process flow and should not be treated as durable storage.

**What I would change with more time**

I would add automated navigation tests for missing/invalid query parameters, repeated navigation and returning scan results from each scanner purpose.

\---

## D7 — Dispatch bag limit and duplicate handling

**Options considered**

* Use a fixed bag capacity.
* Let the branch configure the bag capacity in Settings and enforce it during scanning.

**Choice**

The app uses a configurable bag limit. The default in the current implementation is 20, and Settings accepts values from 1 to 100. During a bag scan, the app rejects duplicate tracking numbers, checks that the shipment exists through the API, and rejects scans when the bag is full. Closing the bag passes the `DispatchBag` object to the summary page.

**Measurements to collect**

|Test|Result on my device|
|-|-:|
|Configured bag limit used for test|TO MEASURE|
|Unique valid shipments added|TO MEASURE|
|Duplicate scan attempts rejected|TO MEASURE|
|Unknown shipment scan attempts rejected|TO MEASURE|
|Scan attempts rejected after reaching the limit|TO MEASURE|
|Bag summary item count compared with accepted scans|TO MEASURE|

**Trade-off accepted**

A configurable limit lets branches adapt the bag size to their workflow while retaining a bounded capacity. Checking each shipment against the API improves correctness but requires a network request per scanned item. The bag summary is currently a local client-side summary; the API does not provide a dispatch-bag manifest endpoint.

**What I would change with more time**

I would test the limit boundary, duplicate and unknown-shipment cases repeatedly under a slow or unavailable network and consider an API-supported manifest if the backend later adds that capability.

\---

## D8 — Windows fallback for device-specific features

**Options considered**

* Attempt to use the same camera and GPS workflow on every platform.
* Detect platform capability and provide a clear fallback where a device feature is unavailable.

**Choice**

The current implementation treats Android as the required device-feature platform. On Windows, camera scanning is unavailable and the scanner page provides manual tracking-number entry. Intake can be recorded without a camera photo or GPS fix, with an explanatory message. The branch finder lists the bundled branches without distance values when location is unavailable. CSV file picking/import and local label generation remain available. The report export uses the platform file-save picker.

**Measurements / verification to collect**

|Windows test|Result on my Windows device|
|-|-|
|Scanner page opens without crashing|TO VERIFY|
|Camera preview hidden/unavailable message shown|TO VERIFY|
|Manual tracking-number entry works|TO VERIFY|
|Intake can be saved without a photo|TO VERIFY|
|Intake can be saved without GPS|TO VERIFY|
|Branch list appears without distance values|TO VERIFY|
|CSV file picker and import work|TO VERIFY|
|Label QR and Code 128 are displayed|TO VERIFY|
|Day report can be saved|TO VERIFY|

**Trade-off accepted**

Platform-aware fallbacks prevent Windows users from encountering unsupported camera/GPS flows and preserve the parts of the workflow that can still run. The trade-off is that Windows does not provide the same photo, live scan or location evidence as Android.

**What I would change with more time**

I would run the complete Windows workflow on the assessment machine, capture a screenshot for each fallback, and consider optional Windows hardware support only if the target devices and permissions are available.

\---

## Final review before submission

* \[ ] Replace every `TO MEASURE` and `TO VERIFY` entry with actual results from my own tests.
* \[ ] Keep the test conditions consistent and include the device model and Android/Windows version in the notes below.
* \[ ] Compare the measurements with the choices and explain any result that changed my decision.
* \[ ] Capture the required screenshots and keep them in `docs/week9/`.
* \[ ] Complete the signed handwritten D1–D8 summary and photograph it through the app's UC2 intake camera, as required by the lab.

### Test environment

|Item|My test environment|
|-|-|
|Android phone model|TO FILL|
|Android version|TO FILL|
|Windows device / version|TO FILL|
|App build / commit|TO FILL|
|Test date|TO FILL|



