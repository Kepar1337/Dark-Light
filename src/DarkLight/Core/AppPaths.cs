using System.IO;

namespace DarkLight.Core;

/// <summary>
/// Central place for every path the application writes to.
/// Everything lives under <c>%APPDATA%\DarkLight</c>; no admin rights required.
/// </summary>
internal static class AppPaths
{
    private const string FolderName = "DarkLight";

    /// <summary><c>%APPDATA%\DarkLight</c>. Created on first access.</summary>
    public static string DataDirectory { get; } = CreateDataDirectory();

    /// <summary><c>%APPDATA%\DarkLight\logs</c>.</summary>
    public static string LogDirectory { get; } = Path.Combine(DataDirectory, "logs");

    /// <summary>Serilog rolling-file template: <c>darklight-yyyyMMdd.log</c>.</summary>
    public static string LogFileTemplate { get; } = Path.Combine(LogDirectory, "darklight-.log");

    /// <summary><c>%APPDATA%\DarkLight\settings.json</c>.</summary>
    public static string SettingsFile { get; } = Path.Combine(DataDirectory, "settings.json");

    /// <summary>Temporary file used for the atomic settings write (FR-41).</summary>
    public static string SettingsTempFile { get; } = SettingsFile + ".tmp";

    /// <summary>Where an unreadable settings file is moved to (FR-42).</summary>
    public static string CorruptSettingsFile { get; } = Path.Combine(DataDirectory, "settings.corrupt.json");

    private static string CreateDataDirectory()
    {
        string path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            FolderName);
        Directory.CreateDirectory(path);
        return path;
    }
}
