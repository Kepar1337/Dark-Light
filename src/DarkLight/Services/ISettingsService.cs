using DarkLight.Core;

namespace DarkLight.Services;

public interface ISettingsService
{
    /// <summary>Raised after settings were persisted, so services can react to a changed schedule (FR-25).</summary>
    event EventHandler? Changed;

    AppSettings Settings { get; }

    /// <summary>Reads the settings file, falling back to defaults if it is missing or unreadable (FR-42).</summary>
    void Load();

    /// <summary>Queues a write, coalescing bursts such as widget dragging into one disk hit (§6).</summary>
    void Save();

    /// <summary>Writes immediately, bypassing the debounce. Used on exit.</summary>
    void SaveNow();
}
