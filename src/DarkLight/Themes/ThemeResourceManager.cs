using System.Windows;
using DarkLight.Core;
using DarkLight.Services;

namespace DarkLight.Themes;

/// <summary>
/// Swaps the colour dictionary when the Windows theme changes, so the widget and the settings window
/// follow the system instead of staying light on a dark desktop (FR-39).
/// </summary>
internal sealed class ThemeResourceManager : IDisposable
{
    private const string LightDictionary = "/Themes/Colors.Light.xaml";
    private const string DarkDictionary = "/Themes/Colors.Dark.xaml";

    private readonly IThemeService _themeService;

    private ResourceDictionary? _current;

    public ThemeResourceManager(IThemeService themeService)
    {
        _themeService = themeService;
        _themeService.ThemeChanged += OnThemeChanged;
    }

    public void Apply(ThemeMode mode)
    {
        Application? application = Application.Current;
        if (application is null)
        {
            return;
        }

        var next = new ResourceDictionary
        {
            Source = new Uri(mode == ThemeMode.Light ? LightDictionary : DarkDictionary, UriKind.Relative),
        };

        // Insert first so the colour keys stay behind the control styles that reference them.
        application.Resources.MergedDictionaries.Insert(0, next);

        if (_current is not null)
        {
            application.Resources.MergedDictionaries.Remove(_current);
        }

        _current = next;
    }

    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e) =>
        Application.Current?.Dispatcher.BeginInvoke(() => Apply(e.Mode));

    public void Dispose() => _themeService.ThemeChanged -= OnThemeChanged;
}
