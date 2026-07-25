namespace DarkLight.Core;

/// <summary>The two Windows color modes this application switches between.</summary>
public enum ThemeMode
{
    Light,
    Dark,
}

public static class ThemeModeExtensions
{
    public static ThemeMode Opposite(this ThemeMode mode) =>
        mode == ThemeMode.Light ? ThemeMode.Dark : ThemeMode.Light;

    /// <summary>Ukrainian display name used across the tray tooltip, widget and settings window.</summary>
    public static string ToDisplayName(this ThemeMode mode) =>
        mode == ThemeMode.Light ? "світла" : "темна";
}
