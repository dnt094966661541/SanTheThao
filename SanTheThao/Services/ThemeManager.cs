namespace SanTheThao.Services;

public static class ThemeManager
{
    private const string Key = "theme";

    // "light", "dark" hoặc "system"
    public static string Current => Preferences.Default.Get(Key, "light");

    public static void Apply(string? mode = null)
    {
        mode ??= Current;
        if (Application.Current is { } app)
        {
            app.UserAppTheme = mode switch
            {
                "dark" => AppTheme.Dark,
                "system" => AppTheme.Unspecified,
                _ => AppTheme.Light
            };
        }
    }

    public static void Save(string mode)
    {
        Preferences.Default.Set(Key, mode);
        Apply(mode);
    }
}