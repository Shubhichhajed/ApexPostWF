#if ANDROID
using Android.App;
using Android.Content.PM;
using Android.OS;

namespace ApexPost.Branch;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        // MAUI's navigation fragments can outlive the view hierarchy that owns them.
        // Starting without restored Activity state prevents stale navigation fragments
        // (including navigation_header_container) from being attached to a new page.
        base.OnCreate(null);
    }
}
#endif
