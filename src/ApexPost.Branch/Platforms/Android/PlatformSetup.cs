#if ANDROID
using Microsoft.Maui.Handlers;

namespace ApexPost.Branch;

public static class PlatformSetup
{
    public static void Configure()
    {
        EntryHandler.Mapper.AppendToMapping("ApexPostUnderline", (handler, view) =>
        {
            handler.PlatformView.Background = null;
        });
        ButtonHandler.Mapper.AppendToMapping("ApexPostButtonText", (handler, view) =>
        {
            handler.PlatformView.SetAllCaps(false);
        });
    }
}
#endif
