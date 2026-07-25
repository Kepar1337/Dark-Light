using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkLight.Core;
using DarkLight.Services;
using DarkLight.Views;

namespace DarkLight.ViewModels;

public sealed partial class WidgetViewModel : ObservableObject, IDisposable
{
    private readonly IThemeService _themeService;
    private readonly ISettingsService _settingsService;
    private readonly IWindowManager _windowManager;

    [ObservableProperty]
    private bool _isDark;

    [ObservableProperty]
    private string _scheduleText = string.Empty;

    [ObservableProperty]
    private bool _isScheduleVisible;

    /// <summary>True while <see cref="Refresh"/> writes the bound properties, to break the feedback
    /// loop between the switch and the theme it applies.</summary>
    private bool _refreshing;

    public WidgetViewModel(
        IThemeService themeService,
        ISettingsService settingsService,
        IWindowManager windowManager,
        TrayViewModel menu)
    {
        _themeService = themeService;
        _settingsService = settingsService;
        _windowManager = windowManager;
        MenuContext = menu;

        _themeService.ThemeChanged += OnThemeChanged;
        _settingsService.Changed += OnSettingsChanged;

        Refresh();
    }

    /// <summary>Backs the shared context menu (FR-38).</summary>
    public TrayViewModel MenuContext { get; }

    /// <summary>Called on a double click on the widget background (FR-38).</summary>
    public void RequestSettings() => _windowManager.ShowSettings();

    partial void OnIsDarkChanged(bool value)
    {
        if (_refreshing)
        {
            return;
        }

        _themeService.Apply(value ? ThemeMode.Dark : ThemeMode.Light, ApplySource.User);
    }

    [RelayCommand]
    private void Toggle() => _themeService.Toggle(ApplySource.User);

    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e) => DispatchRefresh();

    private void OnSettingsChanged(object? sender, EventArgs e) => DispatchRefresh();

    private void DispatchRefresh() => Application.Current?.Dispatcher.BeginInvoke(Refresh);

    private void Refresh()
    {
        _refreshing = true;
        try
        {
            IsDark = _themeService.CurrentTheme == ThemeMode.Dark;

            ScheduleSettings schedule = _settingsService.Settings.Schedule;
            IsScheduleVisible = schedule.IsActive;

            if (schedule.IsActive)
            {
                (DateTime at, ThemeMode mode) = ScheduleCalculator.GetNextTransition(
                    DateTime.Now,
                    schedule.LightStart,
                    schedule.DarkStart);

                ScheduleText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Розклад: {mode.ToDisplayName()} о {at:HH\\:mm}");
            }
            else
            {
                ScheduleText = string.Empty;
            }
        }
        finally
        {
            _refreshing = false;
        }
    }

    public void Dispose()
    {
        _themeService.ThemeChanged -= OnThemeChanged;
        _settingsService.Changed -= OnSettingsChanged;
    }
}
