# ApexPost Branch MAUI Design

## Project structure and boundaries

`ApexPost.Branch` targets Android and Windows and references the generated `ApexPost.Client`; it does not reference the API or Infrastructure projects. `IShipmentDataService` is the API boundary. `ApiShipmentDataService` maps generated DTOs to screen models and maps status/problem details to `AppApiException`. Device-only operations use `DeviceFeaturesService` and `LocalOperationsStore`; no API contracts or API projects are changed.

Pages and reusable ContentViews use XAML with compiled bindings. Pages, controls, and DataTemplates declare `x:DataType`; the project treats `XC0022` and `XC0025` as errors. Code-behind is limited to visual event forwarding and device-preview setup. CommunityToolkit.Mvvm supplies `ObservableObject`, `[ObservableProperty]` partial properties, and `[RelayCommand]`; the former handwritten MVVM helper classes were removed. Async commands prevent concurrent execution, with CSV import cancellation and CanExecute notifications where user input controls command availability.

## Native handlers, styles, and themes

`EntryHandler` customizations remove platform-specific borders/underlines. `ButtonHandler` has an additional platform mapping for consistent action-button presentation. `Resources/Styles/Colors.xaml`, `Styles.xaml`, `LightTheme.xaml`, and `DarkTheme.xaml` are separate dictionaries. Fixed sizes use static resources; theme-following colors use dynamic resources. Implicit control styles, `BasedOn`, `AppThemeBinding`, built-in `{OnPlatform}`, and the custom `{markup:OnPlatform}` are used for shared and platform-specific presentation. Settings persists System/Light/Dark in Preferences; System follows runtime device-theme changes.

## Existing screens

- Sign-in uses a scrollable form; credentials are not embedded in the app.
- Dashboard uses a responsive statistic `Grid` and an `AbsoluteLayout` floating New shipment action. Its API request respects the server's 50-item maximum.
- Shipments combines `FlexLayout` status chips, server-side filters, pagination, and shipment selection.
- Details is XAML-driven. `IsOverviewSelected` switches the Overview and Scans views; details reload from the API by tracking number. The page also displays local counter-intake records.
- Create/edit uses bound fields and pickers. `ValidationErrors` is replaced on API validation failures so `PropertyChanged` updates each field message; corrected fields clear their own stale messages. `TrackingNumberBehavior` uppercases and validates `APX-` plus eight digits, and `NumericRangeBehavior` validates weight input.
- The API has no branch-assignment field; `SelectedBranch` remains informational and is not submitted.

## URI navigation and routes

Registered detail routes are `shipment-details`, `shipment-edit`, `scanner`, `intake`, `dispatch-bag`, `bag-summary`, `label`, `csv-import`, `branch-finder`, and `day-report`. Existing absolute Shell destinations remain `//dashboard`, `//shipments`, `//new-shipment`, and `//settings`. Route pages have parameterless constructors; ViewModels receive arguments through `IQueryAttributable` and do not inspect page objects.

| Route | Data passed | Flow |
|---|---|---|
| `shipment-details?trackingNumber=...` | Simple tracking-number query; reload from API | Shipment list or scanner result |
| `shipment-edit?trackingNumber=...` | Optional tracking-number query; no value means create | Details Edit or scanner Create shipment |
| `scanner?purpose=find\|intake\|bag` | Purpose query; optional bag count | Global Scan, intake or dispatch bag |
| `intake?trackingNumber=...` | Simple query; scanner can return `scanResult` | Shipment details |
| `bag-summary` | Complex `DispatchBag` object via `ShellNavigationQueryParameters` | Close dispatch bag |
| `label?trackingNumber=...` | Simple query; reload shipment | Shipment details |
| `csv-import`, `branch-finder`, `day-report` | No route arguments | Settings |

The scanner returns its decoded/manual value to the prior page via `GoToAsync("..", parameters)`. Completed bag state is passed as an object; shipment details, edit, and label pass only a tracking-number ID and load current API data. Create/edit returns with relative Shell navigation. The bottom bar adds a global Scan action while preserving flyout and tab destinations.

## Week 9 use cases and fallbacks

| Use case | Behavior | Windows fallback |
|---|---|---|
| UC1 Scan to find | Shared ZXing scanner, torch and manual entry; API lookup opens details, 404 offers create with the tracking number prefilled | Camera is unavailable; manual entry remains |
| UC2 Counter intake | Camera permission on photo action; photo stored under `AppDataDirectory`; condition/notes and marked GPS fix are stored locally | Save intake without photo/GPS and show an unavailable message |
| UC3 Dispatch bag | Checks shipments against the API; duplicate, unknown and over-limit scans are rejected; default limit 20, Settings limit 1–100; successful/rejected scan haptics; bag summary receives the object | Shared scanner's manual-entry path |
| UC4 Shipment label | ZXing QR and Code 128 with tracking number, recipient city and weight | Generation view works; camera scanning is unavailable |
| UC5 CSV import | Platform-filtered CSV picker; grouped valid/invalid preview; max 100 rows; skip invalids and continue; individual API 400/409 status per row; progress and Cancel | File picker/import supported |
| UC6 Nearest branch | Reads nine bundled branches, requests location when opened, sorts by `Location.CalculateDistance` | Show branch directory without distances |
| UC7 Day report | Local intake count by condition; CSV exported through Toolkit FileSaver | Native save dialog |

Toolkit converters are used for optional photos and busy/nullable UI; app converters format photo paths, coordinates, distances, CSV state, and capacity colors. `TrackingNumberBehavior` and `NumericRangeBehavior` are the two custom Entry behaviors. `EventToCommandBehavior` runs the report load on page appearance with the binding context explicitly connected by `x:Reference`.

## API gaps and local data

- No intake/photo upload exists, so intake records and photos remain device-local.
- There is no bulk-create endpoint; CSV creates rows individually.
- There is no dispatch manifest endpoint; the bag summary is a client-side object, not a server record.
- Shipment branch assignment is unsupported by the API.
- Label generation is local; no print service is present.
- Photo retention cleanup is not automated; removing/replacing the current intake photo deletes that file, while saved records remain.

## Build and evidence

Build commands:

```powershell
dotnet build src/ApexPost.Branch/ApexPost.Branch.csproj -f net10.0-windows10.0.19041.0
dotnet build src/ApexPost.Branch/ApexPost.Branch.csproj -f net10.0-android36.0
```

Windows and Android targets have been built successfully. No Android device/emulator was attached for this implementation session, so no Week 9 screenshots, recordings, personal label/trainer-code capture, or permission-denial evidence are claimed. `DECISIONS.md` must be written by the student from their own measurements; it has intentionally not been generated. `APX-10000001` in the sample CSV is a duplicate candidate from repository test examples and must be checked against the actual submission API before claiming a 409 result.
