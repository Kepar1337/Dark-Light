using System.Text.Json.Serialization;

namespace DarkLight.Core;

/// <summary>Root of <c>%APPDATA%\DarkLight\settings.json</c> (SPEC §6).</summary>
public sealed class AppSettings
{
    public const int CurrentVersion = 1;

    /// <summary>Schema version. A higher number is read best-effort rather than rejected.</summary>
    public int Version { get; set; } = CurrentVersion;

    public ScheduleSettings Schedule { get; set; } = new();

    public WidgetSettings Widget { get; set; } = new();

    public SystemSettings System { get; set; } = new();

    public AppStateSettings State { get; set; } = new();
}

public sealed class ScheduleSettings
{
    public bool Enabled { get; set; }

    [JsonConverter(typeof(TimeOnlyJsonConverter))]
    public TimeOnly LightStart { get; set; } = new(8, 0);

    [JsonConverter(typeof(TimeOnlyJsonConverter))]
    public TimeOnly DarkStart { get; set; } = new(20, 0);

    /// <summary>
    /// A schedule whose two boundaries coincide has no dark or light period at all (FR-26);
    /// it is treated as switched off.
    /// </summary>
    [JsonIgnore]
    public bool IsValid => LightStart != DarkStart;

    [JsonIgnore]
    public bool IsActive => Enabled && IsValid;
}

public sealed class WidgetSettings
{
    public bool Visible { get; set; } = true;

    /// <summary><c>null</c> until the widget has been placed for the first time (FR-33).</summary>
    public double? Left { get; set; }

    public double? Top { get; set; }

    public bool Topmost { get; set; }

    public double Opacity { get; set; } = 1.0;
}

public sealed class SystemSettings
{
    public bool Autostart { get; set; }

    public bool HotkeyEnabled { get; set; } = true;

    public string Hotkey { get; set; } = "Ctrl+Alt+D";
}

/// <summary>Bookkeeping the user never sees in the UI.</summary>
public sealed class AppStateSettings
{
    /// <summary>
    /// While this is in the future the schedule stays silent (§7.2). Persisted so a manual switch
    /// survives a reboot, which is what makes catch-up (FR-23) respect the user's choice.
    /// </summary>
    public DateTime? ManualOverrideUntilUtc { get; set; }

    public DateTime? LastAppliedByScheduleUtc { get; set; }
}
