using ApexPost.Branch.Services;

namespace ApexPost.Branch;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
#if ANDROID || WINDOWS
        PlatformSetup.Configure();
#endif
        return builder.Build();
    }
}
