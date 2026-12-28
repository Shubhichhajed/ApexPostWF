# Week 9 — Branch Operations Toolkit

## Scope and packages

The Branch app continues to call the live ApexPost API through `IShipmentDataService` and `ApiShipmentDataService`. API contracts and API projects are unchanged. The only added packages are `CommunityToolkit.Mvvm`, `CommunityToolkit.Maui`, and `ZXing.Net.Maui.Controls`; barcode scanning is camera-backed on Android, while Windows uses manual entry.

## Shell routes

| Route | Page | Parameters | Navigated from |
|---|---|---|---|
| `shipment-details` | `ShipmentDetailsPage` | `trackingNumber` query; optional returned `scanResult` | Shipments list, dashboard scan result |
| `shipment-edit` | `ShipmentEditPage` | Optional `trackingNumber`; absent means create, present means reload/edit | New Shipment, scanner's create action, details Edit |
| `scanner` | `ScannerPage` | `purpose=find\|intake\|bag`, optional `bagCount` | Global Scan action, intake, dispatch bag |
| `intake` | `IntakePage` | `trackingNumber`; accepts returned `scanResult` | Shipment details |
| `dispatch-bag` | `DispatchBagPage` | None | Settings |
| `bag-summary` | `BagSummaryPage` | `bag` object in `ShellNavigationQueryParameters` | Dispatch bag close |
| `label` | `ShipmentLabelPage` | `trackingNumber`; shipment is reloaded from the API | Shipment details |
| `csv-import` | `CsvImportPage` | None | Settings |
| `branch-finder` | `BranchFinderPage` | None | Settings |
| `day-report` | `DayReportPage` | None | Settings |
| `//dashboard`, `//shipments`, `//new-shipment`, `//settings` | Flyout pages | None | Existing Shell flyout and bottom bar |

Tracking numbers and simple purpose values travel in URI queries. The scanner returns `scanResult` to its prior page via `GoToAsync("..", ShellNavigationQueryParameters)`. Dispatch bag close passes the in-memory `DispatchBag` object to the summary route. Detail/edit/label routes pass a tracking number and reload authoritative shipment data from the API; local intake evidence remains device-local.

## Toolkit MVVM and bindings

The hand-written `ObservableObject` and `RelayCommand` classes were removed. ViewModels use CommunityToolkit.Mvvm `ObservableObject`, `[ObservableProperty]` partial properties, and `[RelayCommand]`; asynchronous work disallows concurrent execution. Sign-in and edit commands notify `CanExecute` when their input properties change. CSV import uses the generated cancellation-aware async command and a Cancel action. Page, control and item-template bindings declare `x:DataType`; `XC0022` and `XC0025` are build errors.

Before: handwritten backing fields, property notification helpers, and command wrappers; pages passed shipment objects through constructors. After: generated observable properties/commands and parameterless Shell pages. `IQueryAttributable` ViewModels receive route parameters; they navigate through Shell routes and use `UserInteractionService` for prompts rather than accessing `Shell.Current.CurrentPage`. `DeviceFeaturesService` owns permission and device APIs and asks the interaction service to show prompts. API detail/edit reads use tracking-number IDs, while the short-lived bag is passed as a complex object to avoid rebuilding a completed scan session.

| Binding helper | Use |
|---|---|
| `PhotoPathToImageSourceConverter` | Device-local intake image with a parcel placeholder |
| `CoordinatesToStringConverter` | Intake coordinates and branch coordinate display |
| `DistanceToStringConverter` | Nearest-branch distance in metres/kilometres |
| `CsvRowStateToColorConverter` | Valid/importing/error CSV row state |
| `BagCountToColorConverter` | Bag capacity status color helper |
| Toolkit `IsNotNullConverter` / `IsNullConverter` | Optional intake photo UI |
| Toolkit `BoolToObjectConverter` | CSV import action feedback color |

Custom behaviors are `TrackingNumberBehavior` (uppercase/format validation and invalid-field feedback) and `NumericRangeBehavior` (weight range/precision). `EventToCommandBehavior` runs the day-report load when the page appears, with its binding context explicitly connected through an `x:Reference`. `UserInteractionService` resolves the active page for alerts so ViewModels do not hold or retrieve page instances.

## Use cases and device behavior

| Use case | Implementation and permission timing | Windows behavior |
|---|---|---|
| UC1 Scan to find | Shared scanner route; asks for camera access when opened; torch and manual entry; API lookup opens details, 404 offers create with the number prefilled | Camera preview is hidden; manual tracking entry remains available |
| UC2 Counter intake | Photo permission is requested only when taking/retaking a photo; image is copied under `AppDataDirectory`; condition/notes and the marked GPS fix (accuracy/time/coordinates) are saved locally | Intake can be saved without camera photo or GPS, with an explicit unavailable message |
| UC3 Dispatch bag | Shared bag scanner automatically resumes after each accepted or rejected scan until the configured limit; each number is checked through the API; duplicates, unknown numbers and over-limit scans are rejected with status/haptic feedback; default limit is 20 and Settings accepts 1–100; close passes the session's actual start/end times and a `DispatchBag` object | Manual scanner entry remains available |
| UC4 Shipment label | ZXing generates QR and Code 128 barcodes for the tracking number, plus city/weight text | Barcode generation is available; scanning is not |
| UC5 CSV import | Platform-filtered `.csv` picker; required-header validation; local parser and 100-row preview maximum; invalid/duplicate rows are skipped while other valid rows continue; API 400/409 errors stay on their rows; import is disabled without valid rows, and cancellation/progress are shown | File picker/import continues without device-only camera/GPS features |
| UC6 Nearest branch | Reads nine bundled branches; asks for location when the finder is opened and sorts by `Location.CalculateDistance` | Lists branches without distances |
| UC7 End-of-day report | Summarizes locally stored intake records by condition and exports CSV with Toolkit FileSaver | FileSaver supplies the platform save destination |

Permission denial shows an explanation and an Open settings action. Device/API errors are surfaced in the screen rather than silently treated as success.

## Themes and styles

`Colors.xaml`, `Styles.xaml`, `LightTheme.xaml`, and `DarkTheme.xaml` are separate dictionaries. Settings stores System/Light/Dark in Preferences; System tracks the device theme. Theme-dependent colors use dynamic resources, fixed dimensions use static values, common controls have implicit styles, and explicit styles derive from `BasedOn`. `AppThemeBinding` and platform-specific control sizes/padding are used for theme/platform adaptation. Button and Entry handlers have platform customizations.

## API boundaries and limitations

- The API has no intake/photo upload endpoint. Intake records and photos remain in the app's private data directory and are not visible to other devices.
- The API has no shipment branch-assignment field; the existing branch picker is informational and is not submitted.
- The API has no bulk-create or dispatch-bag endpoint. CSV rows are created individually; the bag summary is an in-memory client result, not a server manifest.
- Label generation is local and does not invoke a print service.
- Local photo cleanup/retention is not automated; removing or replacing a photo deletes the current file, but older saved intake evidence remains.

## Week 9 evidence inventory

The following nine PNG files are now present in `docs/week9/`. The filename suggests the likely subject; check each image against the exact rubric scenario before counting it as evidence. A file's presence alone does not verify its screen contents, theme, permission state, or that it was captured from the required device.

| Attached candidate | Likely subject from filename | Evidence still to confirm |
|---|---|---|
| [`scan-review.png`](docs/week9/scan-review.png), [`scan-review-2.png`](docs/week9/scan-review-2.png), [`scan-preview-utc.png`](docs/week9/scan-preview-utc.png) | Scanner/scan screens | Confirm preview, successful existing-shipment lookup, and create-shipment offer are all represented; capture both themes if not shown. |
| [`location-gps.png`](docs/week9/location-gps.png) | GPS/location | Confirm whether this shows the requested location fix and/or nearest-branch list; the UC6 sorted list still needs explicit evidence if absent. |
| [`file-picker.png`](docs/week9/file-picker.png), [`file-pick.png`](docs/week9/file-pick.png) | File picker | These do not by filename establish CSV preview, import progress, row-level API errors, or saved report file. |
| [`end-day-report.png`](docs/week9/end-day-report.png) | End-of-day report | Confirm the condition summary and separately capture the saved-file result if absent. |
| [`display.png`](docs/week9/display.png) | Display/settings | Confirm System, Light, and Dark choices are all demonstrated. |
| [`crud.png`](docs/week9/crud.png) | CRUD screen | Confirm which rubric use case it supports before counting it. |

Still explicitly needed unless the attached captures prove otherwise: UC2 intake photo/condition/location and shipment-details record; UC3 several accepted scans, duplicate rejection and bag summary; UC4 QR and Code 128 label; UC5 valid/invalid CSV preview, import progress and API errors; UC6 sorted branch list; denied-permission/Open Settings states; Windows fallbacks; and light/dark coverage for the requested workflows. The personal printed-label scan, signed handwritten D1–D8 page photographed through intake, trainer-code scan, and 60–90 second recording must be captured by the student.

`DECISIONS.md` is intentionally the student's own work and still contains `TO MEASURE`, `TO VERIFY`, and `TO FILL` entries. Replace those only with your actual device observations, measurements, and test environment; do not treat these candidate screenshots as measurements. Confirm that the sample candidate duplicate returns 409 against the submission API.
