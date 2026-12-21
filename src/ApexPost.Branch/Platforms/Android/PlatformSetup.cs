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
    }
}
#endif
