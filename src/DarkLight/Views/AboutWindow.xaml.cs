using System.Windows;
using DarkLight.Services;

namespace DarkLight.Views;

public partial class AboutWindow : Window
{
    private readonly IThemeService _themeService;
    private readonly IWindowManager _windowManager;

    public AboutWindow(IThemeService themeService, IWindowManager windowManager)
    {
        _themeService = themeService;
        _windowManager = windowManager;

        InitializeComponent();
        DataContext = this;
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

    public string Version => typeof(AboutWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    private void OnCheckForUpdatesClick(object sender, RoutedEventArgs e)
    {
        _windowManager.ShowUpdate();
        Close();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
