namespace DarkLight.Core;

/// <summary>Command-line switches understood by the application (FR-44, FR-64).</summary>
/// <param name="Minimized">
/// <c>true</c> when started by the autostart entry (<c>--minimized</c>): no window is shown,
/// only the tray icon and — if enabled — the widget.
/// </param>
/// <param name="Updated">
/// <c>true</c> when started by the previous version right after an update (<c>--updated</c>): that
/// version is still shutting down, so this one waits for the single-instance mutex instead of exiting.
/// </param>
internal sealed record StartupOptions(bool Minimized, bool Updated)
{
    public const string MinimizedSwitch = "--minimized";
    public const string UpdatedSwitch = "--updated";

    public static StartupOptions Parse(string[] args) =>
        new(Has(args, MinimizedSwitch), Has(args, UpdatedSwitch));

    private static bool Has(string[] args, string name) =>
        args.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
}
