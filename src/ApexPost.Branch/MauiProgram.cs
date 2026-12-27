using CommunityToolkit.Maui;
using ApexPost.Branch.Services;
using ZXing.Net.Maui.Controls;

namespace ApexPost.Branch;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseBarcodeReader();

#if ANDROID || WINDOWS
        PlatformSetup.Configure();
#endif
        return builder.Build();
    }
}
