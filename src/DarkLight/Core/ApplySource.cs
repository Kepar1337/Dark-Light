namespace DarkLight.Core;

/// <summary>
/// Who asked for the theme change. This drives the manual-override rule (§7.2): a change made by the
/// user silences the schedule until the next boundary, while a change made <em>by</em> the schedule
/// must not — otherwise the schedule would mute itself after its very first tick.
/// </summary>
public enum ApplySource
{
    /// <summary>Tray click, widget toggle, hotkey or the settings window.</summary>
    User,

    /// <summary>The scheduler applying the theme the current time calls for.</summary>
    Schedule,

    /// <summary>Someone else changed the registry — Windows Settings, another tool.</summary>
    External,
}

public static class ApplySourceExtensions
{
    /// <summary>
    /// External changes count as manual (§7.2): the user turned the theme somewhere else and the
    /// schedule should respect that just the same.
    /// </summary>
    public static bool SetsManualOverride(this ApplySource source) => source != ApplySource.Schedule;
}
