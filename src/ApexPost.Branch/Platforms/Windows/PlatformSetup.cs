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
    }
}
#endif
