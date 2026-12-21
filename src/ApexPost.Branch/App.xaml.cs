using ApexPost.Branch.Services;

namespace ApexPost.Branch;

public partial class App : Application
{
    public static IShipmentDataService DataService { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
        // Week 8: change this one line to switch between API and in-memory data.
        DataService = new ApiShipmentDataService(ApiBaseAddress.Current);
    }

    protected override Window CreateWindow(IActivationState? activationState) => new(new LoginPage()) { Title = "ApexPost Branch" };

    public static void SetRootPage(Page page)
    {
        if (Application.Current?.Windows.Count > 0)
        {
            Application.Current.Windows[0].Page = page;
        }
    }
}
