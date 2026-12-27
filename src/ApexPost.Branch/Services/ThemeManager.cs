namespace ApexPost.Branch.Services;

public static class ThemeManager
{
    private const string ThemePreference = "ApexPost.ThemeMode";

    public static string CurrentMode { get; private set; } = "System";

    public static void Initialize()
    {
        CurrentMode = Preferences.Get(ThemePreference, "System");
        Apply(CurrentMode);
    }

    public static void SetMode(string mode)
    {
        if (mode is not ("System" or "Light" or "Dark")) { throw new ArgumentOutOfRangeException(nameof(mode)); }
        CurrentMode = mode;
        Preferences.Set(ThemePreference, mode);
        Apply(mode);
    }

    public static void ApplySystemTheme(AppTheme theme)
    {
        if (CurrentMode == "System") { ReplaceThemeDictionary(theme); }
    }

    private static void Apply(string mode)
    {
        var application = Application.Current ?? throw new InvalidOperationException("The MAUI application is not initialized.");
        application.UserAppTheme = mode switch
        {
            "Light" => AppTheme.Light,
            "Dark" => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
        var theme = mode switch
        {
            "Light" => AppTheme.Light,
            "Dark" => AppTheme.Dark,
            _ => application.RequestedTheme
        };
        ReplaceThemeDictionary(theme);
    }

    private static void ReplaceThemeDictionary(AppTheme theme)
    {
        var dictionaries = Application.Current!.Resources.MergedDictionaries;
        var existing = dictionaries.FirstOrDefault(dictionary => dictionary is LightTheme or DarkTheme);
        if (existing is not null) { dictionaries.Remove(existing); }
        dictionaries.Add(theme == AppTheme.Dark ? new DarkTheme() : new LightTheme());
    }
}
