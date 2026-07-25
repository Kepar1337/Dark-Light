using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkLight.Core;
using DarkLight.Interop;
using DarkLight.Services;

namespace DarkLight.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private const string TimeFormat = "HH:mm";

    private readonly IThemeService _themeService;
    private readonly ISettingsService _settingsService;
    private readonly IAutostartService _autostartService;
    private readonly HotKeyManager _hotKeyManager;

    [ObservableProperty]
    private bool _isLight;

    [ObservableProperty]
    private bool _isDark;

    [ObservableProperty]
    private string _lightStartText = string.Empty;

    [ObservableProperty]
    private string _darkStartText = string.Empty;

    [ObservableProperty]
    private bool _hasLightStartError;

    [ObservableProperty]
    private bool _hasDarkStartError;

    [ObservableProperty]
    private string _scheduleWarning = string.Empty;

    [ObservableProperty]
    private string _hotkeyWarning = string.Empty;

    private bool _refreshing;

    public SettingsViewModel(
        IThemeService themeService,
        ISettingsService settingsService,
        IAutostartService autostartService,
        HotKeyManager hotKeyManager)
    {
        _themeService = themeService;
        _settingsService = settingsService;
        _autostartService = autostartService;
        _hotKeyManager = hotKeyManager;

        _themeService.ThemeChanged += OnThemeChanged;

        Refresh();
    }

    /// <summary>Raised by the "Закрити" button; the window closes itself.</summary>
    public event EventHandler? CloseRequested;

    private AppSettings Settings => _settingsService.Settings;

    public bool ScheduleEnabled
    {
        get => Settings.Schedule.Enabled;
        set => SetSetting(value, Settings.Schedule.Enabled, v => Settings.Schedule.Enabled = v);
    }

    public bool WidgetVisible
    {
        get => Settings.Widget.Visible;
        set => SetSetting(value, Settings.Widget.Visible, v => Settings.Widget.Visible = v);
    }

    public bool WidgetTopmost
    {
        get => Settings.Widget.Topmost;
        set => SetSetting(value, Settings.Widget.Topmost, v => Settings.Widget.Topmost = v);
    }

    public double WidgetOpacity
    {
        get => Settings.Widget.Opacity;
        set
        {
            double clamped = Math.Clamp(Math.Round(value, 2), 0.4, 1.0);
            SetSetting(clamped, Settings.Widget.Opacity, v => Settings.Widget.Opacity = v);
        }
    }

    public bool Autostart
    {
        get => Settings.System.Autostart;
        set
        {
            if (Settings.System.Autostart == value)
            {
                return;
            }

            if (!_autostartService.SetEnabled(value))
            {
                // Revert the checkbox: the registry write failed (§10).
                MessageBox.Show(
                    "Не вдалося змінити автозапуск.",
                    "Dark-Light",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                OnPropertyChanged();
                return;
            }

            Settings.System.Autostart = value;
            _settingsService.SaveNow();
            OnPropertyChanged();
        }
    }

    public bool HotkeyEnabled
    {
        get => Settings.System.HotkeyEnabled;
        set
        {
            if (SetSetting(value, Settings.System.HotkeyEnabled, v => Settings.System.HotkeyEnabled = v))
            {
                RefreshHotkeyWarning();
            }
        }
    }

    public string Hotkey
    {
        get => Settings.System.Hotkey;
        set
        {
            if (SetSetting(value, Settings.System.Hotkey, v => Settings.System.Hotkey = v))
            {
                RefreshHotkeyWarning();
            }
        }
    }

    [RelayCommand]
    private void SetLight() => _themeService.Apply(ThemeMode.Light, ApplySource.User);

    [RelayCommand]
    private void SetDark() => _themeService.Apply(ThemeMode.Dark, ApplySource.User);

    [RelayCommand]
    private void ToggleNow() => _themeService.Toggle(ApplySource.User);

    [RelayCommand]
    private void OpenLogs()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.LogDirectory);
            Process.Start(new ProcessStartInfo(AppPaths.LogDirectory) { UseShellExecute = true });
        }
        catch (Exception)
        {
            MessageBox.Show(
                $"Не вдалося відкрити папку:\n{AppPaths.LogDirectory}",
                "Dark-Light",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    partial void OnIsLightChanged(bool value)
    {
        if (!_refreshing && value)
        {
            SetLight();
        }
    }

    partial void OnIsDarkChanged(bool value)
    {
        if (!_refreshing && value)
        {
            SetDark();
        }
    }

    partial void OnLightStartTextChanged(string value)
    {
        if (_refreshing)
        {
            return;
        }

        if (!TryParseTime(value, out TimeOnly parsed))
        {
            HasLightStartError = true;
            return;
        }

        HasLightStartError = false;
        Settings.Schedule.LightStart = parsed;
        _settingsService.SaveNow();
        RefreshScheduleWarning();
    }

    partial void OnDarkStartTextChanged(string value)
    {
        if (_refreshing)
        {
            return;
        }

        if (!TryParseTime(value, out TimeOnly parsed))
        {
            HasDarkStartError = true;
            return;
        }

        HasDarkStartError = false;
        Settings.Schedule.DarkStart = parsed;
        _settingsService.SaveNow();
        RefreshScheduleWarning();
    }

    private static bool TryParseTime(string value, out TimeOnly parsed) =>
        TimeOnly.TryParseExact(
            value,
            TimeFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out parsed);

    /// <summary>Applies a value, persists it and notifies; returns false when nothing changed.</summary>
    private bool SetSetting<T>(T value, T current, Action<T> apply)
    {
        if (EqualityComparer<T>.Default.Equals(value, current))
        {
            return false;
        }

        apply(value);

        // Changes take effect at once; there is no OK button (FR-52).
        _settingsService.SaveNow();
        OnPropertyChanged();
        return true;
    }

    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e) =>
        Application.Current?.Dispatcher.BeginInvoke(Refresh);

    private void Refresh()
    {
        _refreshing = true;
        try
        {
            IsLight = _themeService.CurrentTheme == ThemeMode.Light;
            IsDark = !IsLight;

            LightStartText = Settings.Schedule.LightStart.ToString(TimeFormat, CultureInfo.InvariantCulture);
            DarkStartText = Settings.Schedule.DarkStart.ToString(TimeFormat, CultureInfo.InvariantCulture);
            HasLightStartError = false;
            HasDarkStartError = false;
        }
        finally
        {
            _refreshing = false;
        }

        RefreshScheduleWarning();
        RefreshHotkeyWarning();
        OnPropertyChanged(nameof(ScheduleEnabled));
        OnPropertyChanged(nameof(WidgetVisible));
        OnPropertyChanged(nameof(WidgetTopmost));
        OnPropertyChanged(nameof(WidgetOpacity));
        OnPropertyChanged(nameof(Autostart));
        OnPropertyChanged(nameof(HotkeyEnabled));
        OnPropertyChanged(nameof(Hotkey));
    }

    private void RefreshScheduleWarning() =>
        ScheduleWarning = Settings.Schedule.IsValid
            ? string.Empty
            : "Час світлої і темної теми однаковий — розклад вимкнено.";

    private void RefreshHotkeyWarning()
    {
        // Re-register synchronously: the settings-change hook runs on the dispatcher queue, so
        // LastError would still hold the previous result at this point.
        _hotKeyManager.Reapply();

        HotkeyWarning = _hotKeyManager.LastError is { } error
            ? $"Гарячу клавішу не активовано: {error}."
            : string.Empty;
    }

    public void Dispose() => _themeService.ThemeChanged -= OnThemeChanged;
}
