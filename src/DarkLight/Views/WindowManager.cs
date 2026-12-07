using System.Windows;
using Microsoft.Extensions.DependencyInjection;

namespace DarkLight.Views;

internal sealed class WindowManager : IWindowManager
{
    private readonly IServiceProvider _services;

    private SettingsWindow? _settings;
    private AboutWindow? _about;
    private UpdateWindow? _update;

    public WindowManager(IServiceProvider services) => _services = services;

    public void ShowSettings() => Show(ref _settings);

    public void ShowAbout() => Show(ref _about);

    public void ShowUpdate() => Show(ref _update);

    public void CloseAll()
    {
        Close(ref _settings);
        Close(ref _about);
        Close(ref _update);
    }

    private void Show<TWindow>(ref TWindow? field)
        where TWindow : Window
    {
        if (field is not null)
        {
            field.Show();
            if (field.WindowState == WindowState.Minimized)
            {
                field.WindowState = WindowState.Normal;
            }

            field.Activate();
            return;
        }

        TWindow window = _services.GetRequiredService<TWindow>();
        field = window;

        // The field is cleared on close so the next call builds a fresh window.
        window.Closed += OnWindowClosed;
        window.Show();
        window.Activate();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        if (sender is Window window)
        {
            window.Closed -= OnWindowClosed;
        }

        if (ReferenceEquals(sender, _settings))
        {
            _settings = null;
        }
        else if (ReferenceEquals(sender, _about))
        {
            _about = null;
        }
        else if (ReferenceEquals(sender, _update))
        {
            _update = null;
        }
    }

    private static void Close<TWindow>(ref TWindow? field)
        where TWindow : Window
    {
        field?.Close();
        field = null;
    }
}
