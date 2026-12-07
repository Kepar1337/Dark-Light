using System.Windows;
using DarkLight.Services;
using DarkLight.ViewModels;

namespace DarkLight.Views;

public partial class UpdateWindow : Window
{
    private readonly UpdateViewModel _viewModel;
    private readonly IThemeService _themeService;

    public UpdateWindow(UpdateViewModel viewModel, IThemeService themeService)
    {
        _viewModel = viewModel;
        _themeService = themeService;

        InitializeComponent();
        DataContext = viewModel;

        _viewModel.CloseRequested += OnCloseRequested;
        _themeService.ThemeChanged += OnThemeChanged;
        Loaded += OnLoaded;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TitleBarTheme.Apply(this, _themeService.CurrentTheme);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        TitleBarTheme.Apply(this, _themeService.CurrentTheme);
    }

    protected override void OnClosed(EventArgs e)
    {
        Loaded -= OnLoaded;
        _viewModel.CloseRequested -= OnCloseRequested;
        _themeService.ThemeChanged -= OnThemeChanged;
        _viewModel.CancelPending();
        base.OnClosed(e);
    }

    // The check starts when the window is shown: opening it is the user's explicit request (FR-60).
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        await _viewModel.CheckCommand.ExecuteAsync(null);
    }

    private void OnThemeChanged(object? sender, Core.ThemeChangedEventArgs e) =>
        Dispatcher.BeginInvoke(() => TitleBarTheme.Apply(this, e.Mode));

    private void OnCloseRequested(object? sender, EventArgs e) => Close();
}
