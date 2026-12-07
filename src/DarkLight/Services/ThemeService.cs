using DarkLight.Core;
using DarkLight.Interop;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace DarkLight.Services;

/// <summary>
/// Reads and writes the Windows color mode (FR-1…FR-7).
/// </summary>
internal sealed class ThemeService : IThemeService, IDisposable
{
    private const string PersonalizeKeyPath =
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private const string AppsUseLightThemeValue = "AppsUseLightTheme";
    private const string SystemUsesLightThemeValue = "SystemUsesLightTheme";

    private readonly ILogger<ThemeService> _logger;
    private readonly Lock _gate = new();

    /// <summary>
    /// Raised while this service is writing the registry. The broadcast in step 4 of §7.3 reaches the
    /// hidden SystemEvents window synchronously, so <c>UserPreferenceChanged</c> fires before
    /// <see cref="Apply"/> has returned; without this flag the handler would mistake our own write for
    /// an external one and arm a manual override.
    /// </summary>
    private volatile bool _applying;

    private ThemeMode _lastKnownTheme;

    public ThemeService(ILogger<ThemeService> logger)
    {
        _logger = logger;
        _lastKnownTheme = ReadFromRegistry();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public event EventHandler<ThemeChangedEventArgs>? ThemeChanged;

    public event EventHandler<ThemeApplyFailedEventArgs>? ApplyFailed;

    public ThemeMode CurrentTheme => _lastKnownTheme;

    public ThemeMode ReadFromRegistry() =>
        ReadDword(AppsUseLightThemeValue) == 0 ? ThemeMode.Dark : ThemeMode.Light;

    public bool IsSystemAreaLight() => ReadDword(SystemUsesLightThemeValue) != 0;

    public bool Apply(ThemeMode mode, ApplySource source)
    {
        lock (_gate)
        {
            _applying = true;
            try
            {
                WriteDword(AppsUseLightThemeValue, mode == ThemeMode.Light);
                WriteDword(SystemUsesLightThemeValue, mode == ThemeMode.Light);

                // Before the broadcast, on purpose — see the _applying comment above.
                _lastKnownTheme = mode;

                Broadcast();

                _logger.LogInformation("Theme applied: {Mode} (source: {Source}).", mode, source);
                ThemeChanged?.Invoke(this, new ThemeChangedEventArgs(mode, source));
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to apply theme {Mode} (source: {Source}).", mode, source);
                ApplyFailed?.Invoke(this, new ThemeApplyFailedEventArgs(mode, ex));
                return false;
            }
            finally
            {
                _applying = false;
            }
        }
    }

    public bool Toggle(ApplySource source) => Apply(ReadFromRegistry().Opposite(), source);

    public void SyncFromRegistry()
    {
        if (_applying)
        {
            return;
        }

        ThemeMode actual;
        lock (_gate)
        {
            actual = ReadFromRegistry();
            if (actual == _lastKnownTheme)
            {
                return;
            }

            _lastKnownTheme = actual;
        }

        _logger.LogInformation("Theme was changed outside the application: {Mode}.", actual);
        ThemeChanged?.Invoke(this, new ThemeChangedEventArgs(actual, ApplySource.External));
    }

    public void Rebroadcast()
    {
        Broadcast();
        _logger.LogInformation("Theme change re-broadcast: {Mode}.", _lastKnownTheme);
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General)
        {
            return;
        }

        SyncFromRegistry();
    }

    private static int ReadDword(string valueName)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);

        // Missing key or value means light theme (FR-1).
        return key?.GetValue(valueName) is int value ? value : 1;
    }

    private static void WriteDword(string valueName, bool light)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(PersonalizeKeyPath, writable: true);
        key.SetValue(valueName, light ? 1 : 0, RegistryValueKind.DWord);
    }

    private void Broadcast()
    {
        try
        {
            IntPtr result = NativeMethods.SendMessageTimeout(
                NativeMethods.HWND_BROADCAST,
                NativeMethods.WM_SETTINGCHANGE,
                IntPtr.Zero,
                NativeMethods.ImmersiveColorSet,
                NativeMethods.SMTO_ABORTIFHUNG,
                NativeMethods.BroadcastTimeoutMs,
                out _);

            if (result == IntPtr.Zero)
            {
                // Not an error: some window did not answer within the timeout (§10).
                _logger.LogDebug("WM_SETTINGCHANGE broadcast timed out for at least one window.");
            }
        }
        catch (Exception ex)
        {
            // The registry write already succeeded; a failed broadcast only delays the repaint.
            _logger.LogWarning(ex, "WM_SETTINGCHANGE broadcast failed.");
        }
    }

    public void Dispose() => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
}
