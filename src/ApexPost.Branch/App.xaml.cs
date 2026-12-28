using ApexPost.Branch.Services;

namespace ApexPost.Branch;

public partial class App : Application
{
    public static IShipmentDataService DataService { get; private set; } = null!;
    public static LocalOperationsStore OperationsStore { get; } = new();
    public static DeviceFeaturesService DeviceFeatures { get; } = new();
    public static BranchCatalogService BranchCatalog { get; } = new();
    public static UserInteractionService UserInteraction { get; } = new();

    public App()
    {
        InitializeComponent();
        DataService = new ApiShipmentDataService(ApiBaseAddress.Current);
        ThemeManager.Initialize();
        RequestedThemeChanged += (_, args) => ThemeManager.ApplySystemTheme(args.RequestedTheme);
    }

    protected override Window CreateWindow(IActivationState? activationState) => new(new LoginPage()) { Title = "ApexPost Branch" };

    public static void SetRootPage(Page page)
    {
        ArgumentNullException.ThrowIfNull(page);

        void ReplaceRoot()
        {
            if (Application.Current?.Windows.Count > 0)
            {
                var window = Application.Current.Windows[0];
                if (!ReferenceEquals(window.Page, page))
                {
                    window.Page = page;
                }
            }
        }

        if (MainThread.IsMainThread)
        {
            ReplaceRoot();
        }
        else
        {
            MainThread.BeginInvokeOnMainThread(ReplaceRoot);
        }
    }
}
