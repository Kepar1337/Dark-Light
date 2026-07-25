using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using DarkLight.Core;
using Microsoft.Extensions.Logging;

namespace DarkLight.Services;

/// <summary>Loads and persists <c>settings.json</c> (FR-40…FR-42).</summary>
public sealed class SettingsService : ISettingsService, IDisposable
{
    private static readonly TimeSpan DebounceDelay = TimeSpan.FromMilliseconds(500);

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly ILogger<SettingsService> _logger;
    private readonly SettingsFileLocation _location;
    private readonly Lock _writeGate = new();
    private readonly Timer _debounceTimer;

    private bool _disposed;

    public SettingsService(ILogger<SettingsService> logger, SettingsFileLocation location)
    {
        _logger = logger;
        _location = location;
        _debounceTimer = new Timer(_ => SaveNow(), state: null, Timeout.Infinite, Timeout.Infinite);
    }

    public event EventHandler? Changed;

    public AppSettings Settings { get; private set; } = new();

    public void Load()
    {
        if (!File.Exists(_location.SettingsFile))
        {
            _logger.LogInformation("No settings file yet; starting with defaults.");
            Settings = new AppSettings();
            return;
        }

        try
        {
            string json = File.ReadAllText(_location.SettingsFile);
            AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);

            if (loaded is null)
            {
                throw new JsonException("The settings file deserialized to null.");
            }

            if (loaded.Version > AppSettings.CurrentVersion)
            {
                _logger.LogWarning(
                    "Settings file version {Version} is newer than the supported {Supported}; reading best-effort.",
                    loaded.Version,
                    AppSettings.CurrentVersion);
            }

            Settings = loaded;
            _logger.LogInformation("Settings loaded from {Path}.", _location.SettingsFile);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Settings file is unreadable; falling back to defaults.");
            QuarantineCorruptFile();
            Settings = new AppSettings();
        }
    }

    public void Save()
    {
        if (_disposed)
        {
            return;
        }

        _debounceTimer.Change(DebounceDelay, Timeout.InfiniteTimeSpan);
    }

    public void SaveNow()
    {
        _debounceTimer.Change(Timeout.Infinite, Timeout.Infinite);

        lock (_writeGate)
        {
            try
            {
                string json = JsonSerializer.Serialize(Settings, SerializerOptions);

                // Atomic replace (FR-41): a crash mid-write must not leave a truncated settings file.
                File.WriteAllText(_location.TempFile, json);
                File.Move(_location.TempFile, _location.SettingsFile, overwrite: true);

                _logger.LogDebug("Settings saved.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save settings to {Path}.", _location.SettingsFile);
                return;
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void QuarantineCorruptFile()
    {
        try
        {
            File.Move(_location.SettingsFile, _location.CorruptFile, overwrite: true);
            _logger.LogWarning("The unreadable settings file was moved to {Path}.", _location.CorruptFile);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to quarantine the unreadable settings file.");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _debounceTimer.Dispose();
    }
}
