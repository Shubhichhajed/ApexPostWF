#if WINDOWS
using Microsoft.Maui.Handlers;

namespace ApexPost.Branch;

public static class PlatformSetup
{
    public static void Configure()
    {
        EntryHandler.Mapper.AppendToMapping("ApexPostEntryBorder", (handler, view) =>
        {
            handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
        });
        ButtonHandler.Mapper.AppendToMapping("ApexPostButtonCorner", (handler, view) =>
        {
            handler.PlatformView.CornerRadius = new Microsoft.UI.Xaml.CornerRadius(8);
        });
    }
}
#endif
