using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkLight.Core;
using DarkLight.Services;
using DarkLight.Views;

namespace DarkLight.ViewModels;

public sealed partial class TrayViewModel : ObservableObject, IDisposable
{
    private readonly IThemeService _themeService;
    private readonly ISettingsService _settingsService;
    private readonly IWindowManager _windowManager;

    [ObservableProperty]
    private ImageSource? _iconSource;

    [ObservableProperty]
    private string _toolTipText = "Dark-Light";

    [ObservableProperty]
    private bool _isLight;

    [ObservableProperty]
    private bool _isDark;

    private bool _refreshing;

    public TrayViewModel(
        IThemeService themeService,
        ISettingsService settingsService,
        IWindowManager windowManager)
    {
        _themeService = themeService;
        _settingsService = settingsService;
        _windowManager = windowManager;

        _themeService.ThemeChanged += OnThemeChanged;
        _settingsService.Changed += OnSettingsChanged;

        Refresh();
    }

    /// <summary>Raised when the user picks "Вихід"; the application owns the actual shutdown.</summary>
    public event EventHandler? ExitRequested;

    /// <summary>
    /// Lets one shared menu definition serve both the tray icon and the widget: each host exposes a
    /// <c>MenuContext</c>, so the bindings in AppMenu.xaml resolve regardless of which one owns it.
    /// </summary>
    public TrayViewModel MenuContext => this;

    /// <summary>Two-way bound to the "Показувати віджет" menu item (FR-35).</summary>
    public bool WidgetVisible
    {
        get => _settingsService.Settings.Widget.Visible;
        set
        {
            if (_settingsService.Settings.Widget.Visible == value)
            {
                return;
            }

            _settingsService.Settings.Widget.Visible = value;
            _settingsService.SaveNow();
            OnPropertyChanged();
        }
    }

    /// <summary>Two-way bound to the "Розклад увімкнено" menu item.</summary>
    public bool ScheduleEnabled
    {
        get => _settingsService.Settings.Schedule.Enabled;
        set
        {
            if (_settingsService.Settings.Schedule.Enabled == value)
            {
                return;
            }

            _settingsService.Settings.Schedule.Enabled = value;

            // Immediate: the schedule reacts to the Changed event and catches up right away (FR-25).
            _settingsService.SaveNow();
            OnPropertyChanged();
        }
    }

    [RelayCommand]
    private void Toggle() => _themeService.Toggle(ApplySource.User);

    [RelayCommand]
    private void SetLight() => _themeService.Apply(ThemeMode.Light, ApplySource.User);

    [RelayCommand]
    private void SetDark() => _themeService.Apply(ThemeMode.Dark, ApplySource.User);

    [RelayCommand]
    private void OpenSettings() => _windowManager.ShowSettings();

    [RelayCommand]
    private void OpenAbout() => _windowManager.ShowAbout();

    [RelayCommand]
    private void CheckForUpdates() => _windowManager.ShowUpdate();

    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke(this, EventArgs.Empty);

    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e) => DispatchRefresh();

    private void OnSettingsChanged(object? sender, EventArgs e) => DispatchRefresh();

    private void DispatchRefresh()
    {
        // ThemeChanged can arrive on the SystemEvents thread, settings changes on a timer thread.
        Application.Current?.Dispatcher.BeginInvoke(Refresh);
    }

    private void Refresh()
    {
        if (_refreshing)
        {
            return;
        }

        _refreshing = true;
        try
        {
            ThemeMode theme = _themeService.CurrentTheme;

            IsLight = theme == ThemeMode.Light;
            IsDark = theme == ThemeMode.Dark;
            IconSource = TrayIconLoader.Load(theme, _themeService.IsSystemAreaLight());
            ToolTipText = $"Dark-Light — {theme.ToDisplayName()} тема\n{DescribeSchedule()}";

            OnPropertyChanged(nameof(ScheduleEnabled));
            OnPropertyChanged(nameof(WidgetVisible));
        }
        finally
        {
            _refreshing = false;
        }
    }

    private string DescribeSchedule()
    {
        ScheduleSettings schedule = _settingsService.Settings.Schedule;

        if (!schedule.IsActive)
        {
            return "Розклад: вимкнено";
        }

        (DateTime at, ThemeMode mode) = ScheduleCalculator.GetNextTransition(
            DateTime.Now,
            schedule.LightStart,
            schedule.DarkStart);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Розклад: {mode.ToDisplayName()} о {at:HH\\:mm}");
    }

    public void Dispose()
    {
        _themeService.ThemeChanged -= OnThemeChanged;
        _settingsService.Changed -= OnSettingsChanged;
    }
}
