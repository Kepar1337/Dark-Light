using System.Windows;
using DarkLight.Services;

namespace DarkLight.Views;

public partial class AboutWindow : Window
{
    private readonly IThemeService _themeService;

    public AboutWindow(IThemeService themeService)
    {
        _themeService = themeService;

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

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
