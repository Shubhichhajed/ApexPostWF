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

At the latest local audit, `docs/week9/` contains 28 image files with varied names, including `uc1-create-shipmen.png`, `uc1-found-details.png`, `uc2-intake-light-location.png`, `uc5-import-progress.png`, `d1-decode-1.jpg`, `d1-decode-2.jpg`, `d2-photo-1600.jpg`, several Windows/theme captures, and two files whose names suggest handwritten evidence. Names indicate intended subjects, not verified contents; check each against the rubric and confirm device/theme/permission state before counting it.

| Rubric evidence area | Current evidence by filename | Still verify or capture |
|---|---|---|
| UC1 scan | `uc1-create-shipmen.png`, `uc1-found-details.png`, plus older scan captures | Confirm scanner preview, found shipment, create flow, both required themes, and personal printed-label scan. |
| UC2 intake | `uc2-intake-light-location.png`, `decisions-handwritten-intake.jpg` | Confirm photo, selected condition, GPS accuracy/time, saved details record, and that the summary photo was captured through UC2 if required. |
| UC3 dispatch bag | No clearly named bag capture found | Several accepted scans, duplicate feedback, and bag summary. |
| UC4 label | No clearly named label capture found | QR + Code 128 at readable size, then the personal label scanned by UC1. |
| UC5 CSV | `uc5-import-progress.png`, `file-picker.png`, `file-pick.png` | Valid/invalid grouped preview, row-level API 400/409 result, completion/cancel outcome. |
| UC6 finder / UC7 report | `location-gps.png`, `end-day-report.png` | Confirm sorted distances, report condition counts, and the saved-file result. |
| Themes, permissions, Windows | `display.png`, `DarkThemeWindows.png`, `Windows1.png`–`Windows8.png`, other Windows-themed captures | Verify System/Light/Dark selection, denied/Open Settings messages, and the fallback for each device feature. |
| Personal evidence | `d1-decode-1.jpg`, `d1-decode-2.jpg`, `d2-photo-1600.jpg`, `handwritten-desicion.jpeg` | Confirm these genuinely show the required tests and identify the personal trainer-code scan; filenames alone do not prove this. |

No screen-recording video was found in `docs/week9/` at audit time. The lab asks for one 60–90 second capture of scan → details → intake photo/GPS → back to details → three bag scans → summary. The required filename `decisions-handwritten.jpg` is also absent; similarly named files exist, but verify the trainer's accepted format and the content before renaming or submitting them.

`DECISIONS.md` measurements and claims are not assessed here, per the user's report that the trainer permits excluding that file. Confirm directly whether this waiver also changes the separate personal-summary evidence requirement. A sample duplicate tracking number is only a candidate until the target API returns 409.
