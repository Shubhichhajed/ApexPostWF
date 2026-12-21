using ApexPost.Branch.Services;

namespace ApexPost.Branch;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
#if ANDROID
        PlatformSetup.Configure();
#endif
        builder.ConfigureMauiHandlers(handlers =>
        {
#if WINDOWS
            handlers.AddHandler(typeof(Button), typeof(Microsoft.Maui.Handlers.ButtonHandler));
#endif
        });
        return builder.Build();
    }
}
