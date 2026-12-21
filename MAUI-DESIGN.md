# ApexPost Branch MAUI Design

## Project structure and boundaries

`ApexPost.Branch` is a single .NET MAUI app targeting Android and Windows. Shared `Models`, `Services`, `ViewModels`, XAML pages, reusable controls, resources, and platform folders are grouped in one project. It references the generated `ApexPost.Client`, not the API or Infrastructure projects. `IShipmentDataService` is the app-facing API boundary; `ApiShipmentDataService` maps generated DTOs to screen models and maps API status/problem details to `AppApiException`.

Views declare layout and bindings in XAML. Code-behind initializes bindings and forwards visual lifecycle events only. `ObservableObject`, `RelayCommand`, and `AsyncRelayCommand` provide notification and command behavior without a third-party MVVM dependency.

## Native handlers and platform styling

The MAUI control is rendered by its platform handler: `Entry` → `EntryHandler` → Android `EditText` or WinUI `TextBox`. `Platforms/Android/PlatformSetup.cs` removes the Android underline; the Windows setup removes the default WinUI Entry border. These mapper customizations are scoped to platform startup and do not change shared view models.

Shared resources in `Resources/Styles/Styles.xaml` use `StaticResource`, `DynamicResource`, `BasedOn`, and the built-in `{OnPlatform}` extension for platform-specific content padding and control heights. The login/dashboard also exercise `OnIdiom`. The custom `{markup:Translate}` extension provides app labels, while `{markup:OnPlatform}` selects typed Android/WinUI values for a particular element. Settings persists the selected light/dark theme in app preferences, and the saved theme is applied at startup.

## Layout and interaction decisions

- Sign-in uses a scrollable `VerticalStackLayout` for keyboard/small-window resilience; credentials stay in user configuration and are never embedded in the app.
- Dashboard uses a responsive `Grid` for statistic cards and an `AbsoluteLayout` overlay for the floating New shipment action. The content reserves lower padding so the FAB does not obscure cards; its API request respects the server's maximum page size of 50.
- Shipments combines a `FlexLayout` of status filter chips, a paged `CollectionView`, and the same floating create action. Each chip applies a server-side status filter; “All” clears it.
- Details is entirely XAML. `IsOverviewSelected` in `ShipmentDetailsViewModel` switches the bound overview and scan-history surfaces, with reload/retry and edit commands.
- Create/edit uses a scrollable form. Pickers bind to `SelectedStatus` and `SelectedBranch`; an edited status is submitted through the API status endpoint. The current API has no branch-assignment field, so the branch selection is UI-only and is not persisted; the UI must not imply it is saved.
- Settings separates theme/sign-out controls from the shared bottom navigation bar. Reusable `StatusBadge`, `StatCard`, and `FloatingBottomBar` controls keep repeated presentation consistent.

## Validation and error recovery

The edit VM replaces `ValidationErrors` as a new case-insensitive dictionary whenever server errors change, raising `PropertyChanged` through `SetProperty`. XAML binds each field label to its corresponding dictionary entry; correcting that field clears only its stale message. The tracking-number client-side rule is `APX-` plus exactly eight digits; the API remains authoritative. HTTP 400 field errors are displayed beside inputs; 401 returns to sign-in only for an authenticated request, while a bad sign-in is reported as invalid credentials. 403, 409, 429, and network/server failures have separate messages. Retry actions are exposed for transient connectivity/server failures and rerun the same operation.

## Navigation and API mapping

- Sign-in and sign-out replace the app root; successful sign-in presents `AppShell`.
- Shell absolute routes: `//dashboard`, `//shipments`, `//new-shipment`, `//settings`.
- List → details/edit uses `Navigation.PushAsync` with the selected model and service.
- Successful create/edit uses `PopAsync`; delete returns to the list.
- The bottom bar highlights its active route and avoids re-navigating to it.

| Screen/action | API endpoint |
|---|---|
| Sign-in | `POST /api/v2/auth/login` |
| Dashboard and paged/filterable list | `GET /api/v2/shipments?page=&pageSize=&status=&city=` |
| Details | `GET /api/v2/shipments/{trackingNumber}` |
| Scan history | `GET /api/v2/shipments/{trackingNumber}/scans` |
| Create | `POST /api/v2/shipments` |
| Edit recipient/parcel data | `PUT /api/v2/shipments/{trackingNumber}` |
| Edit status | `PUT /api/v2/shipments/{trackingNumber}/status` |
| Delete | `DELETE /api/v2/shipments/{trackingNumber}` |

## Evidence and known limits

Screenshots belong in `docs/week7-8/` and should be captured from real Windows and Android runs in light and dark themes. Include API-backed 400 validation, 409 conflict, 403 forbidden, and expired-session evidence, clearly naming each platform/scenario. Do not fabricate unavailable device states; record any missing emulator/runtime or reproducible API setup in the evidence notes. The API does not expose branch assignment, so the branch-picker value is not part of the persisted shipment model.
