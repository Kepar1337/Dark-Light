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
}
