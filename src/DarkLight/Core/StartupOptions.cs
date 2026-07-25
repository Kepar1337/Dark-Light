namespace DarkLight.Core;

/// <summary>Command-line switches understood by the application (FR-44).</summary>
/// <param name="Minimized">
/// <c>true</c> when started by the autostart entry (<c>--minimized</c>): no window is shown,
/// only the tray icon and — if enabled — the widget.
/// </param>
internal sealed record StartupOptions(bool Minimized)
{
    public const string MinimizedSwitch = "--minimized";

    public static StartupOptions Parse(string[] args)
    {
        bool minimized = args.Any(a => string.Equals(a, MinimizedSwitch, StringComparison.OrdinalIgnoreCase));
        return new StartupOptions(minimized);
    }
}
