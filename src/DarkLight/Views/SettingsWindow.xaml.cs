using System.Windows;
using DarkLight.Services;
using DarkLight.ViewModels;

namespace DarkLight.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;
    private readonly IThemeService _themeService;

    public SettingsWindow(SettingsViewModel viewModel, IThemeService themeService)
    {
        _viewModel = viewModel;
        _themeService = themeService;

        InitializeComponent();
        DataContext = viewModel;

        _viewModel.CloseRequested += OnCloseRequested;
        _themeService.ThemeChanged += OnThemeChanged;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TitleBarTheme.Apply(this, _themeService.CurrentTheme);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);

        // Applied again after the first paint: set before it, DWM still repaints the caption with the
        // system default.
        TitleBarTheme.Apply(this, _themeService.CurrentTheme);
    }

    private void OnThemeChanged(object? sender, Core.ThemeChangedEventArgs e) =>
        Dispatcher.BeginInvoke(() => TitleBarTheme.Apply(this, e.Mode));

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.CloseRequested -= OnCloseRequested;
        _themeService.ThemeChanged -= OnThemeChanged;
        _viewModel.Dispose();
        base.OnClosed(e);
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();
}
