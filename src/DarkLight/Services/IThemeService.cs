using DarkLight.Core;

namespace DarkLight.Services;

public interface IThemeService
{
    /// <summary>Raised after the theme was applied, or after an external change was detected.</summary>
    event EventHandler<ThemeChangedEventArgs>? ThemeChanged;

    /// <summary>Raised when the registry write failed; the UI shows a message, the process keeps running.</summary>
    event EventHandler<ThemeApplyFailedEventArgs>? ApplyFailed;

    /// <summary>The last theme this service knows about, without touching the registry.</summary>
    ThemeMode CurrentTheme { get; }

    /// <summary>Reads <c>AppsUseLightTheme</c> straight from the registry (FR-1).</summary>
    ThemeMode ReadFromRegistry();

    /// <summary>
    /// Reads <c>SystemUsesLightTheme</c>, which drives the taskbar and notification area brightness
    /// and therefore decides which tray icon set to use (FR-15).
    /// </summary>
    bool IsSystemAreaLight();

    /// <summary>Writes both registry values and broadcasts the change (§7.3). Returns false on failure.</summary>
    bool Apply(ThemeMode mode, ApplySource source);

    /// <summary>Switches to the opposite of the theme currently in the registry (FR-5).</summary>
    bool Toggle(ApplySource source);

    /// <summary>
    /// Re-reads the registry and raises <see cref="ThemeChanged"/> with <see cref="ApplySource.External"/>
    /// if it no longer matches what this service last applied. Safety net behind
    /// <c>UserPreferenceChanged</c> (FR-6).
    /// </summary>
    void SyncFromRegistry();

    /// <summary>
    /// Repeats the <c>WM_SETTINGCHANGE</c> broadcast for the theme already in the registry, without
    /// writing anything. Explorer does not re-read the registry on its own, so a broadcast it missed
    /// (for example one sent while the machine was still waking up) leaves the shell in the old theme.
    /// </summary>
    void Rebroadcast();
}
