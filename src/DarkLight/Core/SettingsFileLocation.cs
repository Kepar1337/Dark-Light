using System.IO;

namespace DarkLight.Core;

/// <summary>
/// The three paths the settings service touches. Injected rather than read from <see cref="AppPaths"/>
/// directly so tests can point it at a temporary directory instead of the real %APPDATA%.
/// </summary>
public sealed record SettingsFileLocation(string SettingsFile, string TempFile, string CorruptFile)
{
    public static SettingsFileLocation Default { get; } = new(
        AppPaths.SettingsFile,
        AppPaths.SettingsTempFile,
        AppPaths.CorruptSettingsFile);

    public static SettingsFileLocation ForDirectory(string directory) => new(
        Path.Combine(directory, "settings.json"),
        Path.Combine(directory, "settings.json.tmp"),
        Path.Combine(directory, "settings.corrupt.json"));
}
