# ApexPost Branch MAUI Design

## Project structure

`ApexPost.Branch` is one MAUI project for Android and Windows. It contains shared Models, Services, MVVM, Views (XAML), Controls, Resources, and platform folders. It references only `ApexPost.Client`; it does not reference API or infrastructure projects.

## Handler flow

MAUI control → handler → native view: `Entry` → `EntryHandler` → Android `EditText` or WinUI `TextBox`. Android removes the native Entry underline in `PlatformSetup.cs`; Windows uses the WinUI-native button surface.

## XAML decisions

XAML compilation is enabled by the MAUI SDK and `.xaml.cs` calls `InitializeComponent`. XAML gives compile-time validation, generated initialization code, and clear UI hierarchy. Shared colours and styles live in `Resources/Styles`; styles use `StaticResource`, `DynamicResource`, `BasedOn`, binding converters, `OnPlatform`, `OnIdiom`, and the custom `{markup:Translate}` extension.

## Layout choices

- Sign-in: `VerticalStackLayout` is best for a narrow sign-in form; `OnIdiom` adjusts padding/font size.
- Dashboard: `Grid` aligns adaptive statistic cards; `FlexLayout` wraps quick actions.
- Shipments: `Grid` provides header/content/paging structure and `CollectionView` lists cards efficiently.
- Details: `ScrollView`/`Grid` suit long labelled fields and the content-switching host.
- Create/edit: `ScrollView` and `Grid` support long phone/desktop forms.
- Settings: `Grid` separates settings content from the custom bottom bar.
- Shipments cards use a status badge overlay-style label; a floating bottom bar is a custom `ContentView`.

## MVVM

View → ViewModel → `IShipmentDataService` → generated typed client → ApexPost API. `ObservableObject`, `RelayCommand`, and `AsyncRelayCommand` are hand-written. Services are constructed once and passed to ViewModels; pages never call HTTP directly.

## Navigation map

- Sign-in and sign-out: page root switch.
- Successful sign-in: `Application.MainPage` becomes `AppShell`.
- Main structure: Shell flyout; absolute routes `//dashboard`, `//shipments`, `//new-shipment`, `//settings`.
- List to details/edit: `Navigation.PushAsync` with constructor-passed shipment/service.
- Save/delete: `PopAsync` or `PopToRootAsync`.
- Details: custom `ContentView` host swaps Overview and Scan History.
- Bottom bar: custom `ContentView` highlights `ActiveRoute` and never navigates to the active route.

## API endpoints

| Screen | Endpoint |
|---|---|
| Sign-in | `POST /api/v2/auth/login` |
| Dashboard | `GET /api/v2/shipments` |
| Shipments | `GET /api/v2/shipments?page=&pageSize=&status=&city=` |
| Details | `GET /api/v2/shipments/{trackingNumber}` |
| Scan history | `GET /api/v2/shipments/{trackingNumber}/scans` |
| Create | `POST /api/v2/shipments` |
| Edit | `PUT /api/v2/shipments/{trackingNumber}` |
| Delete | `DELETE /api/v2/shipments/{trackingNumber}` |

## Unsupported behavior

No unsupported API capability was added locally. Status transitions are shown and sent through the API when extended UI is used; allowed transitions remain server-enforced.
