using DarkLight.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace DarkLight.Services;

/// <summary>Manages the per-user autostart entry (FR-43). No admin rights are involved.</summary>
internal sealed class AutostartService : IAutostartService
{
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DarkLight";

    private readonly ILogger<AutostartService> _logger;

    public AutostartService(ILogger<AutostartService> logger) => _logger = logger;

    public bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(ValueName) is string value && value.Length > 0;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read the autostart entry.");
            return false;
        }
    }

    public bool SetEnabled(bool enabled)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

            if (!enabled)
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
                _logger.LogInformation("Autostart entry removed.");
                return true;
            }

            key.SetValue(ValueName, BuildCommandLine(), RegistryValueKind.String);
            _logger.LogInformation("Autostart entry written.");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to write the autostart entry.");
            return false;
        }
    }

    private static string BuildCommandLine()
    {
        // Environment.ProcessPath only: Assembly.Location is empty in a single-file build and
        // AppContext.BaseDirectory points at the extraction directory (FR-43).
        string? path = Environment.ProcessPath;

        if (string.IsNullOrEmpty(path))
        {
            throw new InvalidOperationException("Environment.ProcessPath is empty.");
        }

        return $"\"{path}\" {StartupOptions.MinimizedSwitch}";
    }
}
