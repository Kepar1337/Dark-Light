using System.Globalization;
using System.IO;
using DarkLight.Core;
using DarkLight.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace DarkLight.Tests;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly SettingsFileLocation _location;

    public SettingsServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "DarkLight.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _location = SettingsFileLocation.ForDirectory(_directory);
    }

    [Fact]
    public void Load_WithNoFile_UsesDefaults()
    {
        using SettingsService service = CreateService();

        service.Load();

        Assert.Equal(AppSettings.CurrentVersion, service.Settings.Version);
        Assert.False(service.Settings.Schedule.Enabled);
        Assert.Equal(new TimeOnly(8, 0), service.Settings.Schedule.LightStart);
        Assert.Equal(new TimeOnly(20, 0), service.Settings.Schedule.DarkStart);
        Assert.True(service.Settings.Widget.Visible);
        Assert.Null(service.Settings.Widget.Left);
        Assert.Equal("Ctrl+Alt+D", service.Settings.System.Hotkey);
    }

    [Fact]
    public void Load_WithCorruptFile_QuarantinesItAndUsesDefaults()
    {
        File.WriteAllText(_location.SettingsFile, "{ this is not json");

        using SettingsService service = CreateService();
        service.Load();

        Assert.True(File.Exists(_location.CorruptFile));
        Assert.False(File.Exists(_location.SettingsFile));
        Assert.Equal(new TimeOnly(8, 0), service.Settings.Schedule.LightStart);
    }

    [Fact]
    public void Load_WithNewerVersion_ReadsBestEffortInsteadOfThrowing()
    {
        File.WriteAllText(
            _location.SettingsFile,
            """
            { "version": 99, "schedule": { "enabled": true, "lightStart": "07:15", "darkStart": "21:45" } }
            """);

        using SettingsService service = CreateService();
        service.Load();

        Assert.Equal(99, service.Settings.Version);
        Assert.True(service.Settings.Schedule.Enabled);
        Assert.Equal(new TimeOnly(7, 15), service.Settings.Schedule.LightStart);
        Assert.False(File.Exists(_location.CorruptFile));
    }

    [Fact]
    public void SaveNow_WritesTimesAsHourMinuteAndLeavesNoTempFile()
    {
        using SettingsService service = CreateService();
        service.Load();
        service.Settings.Schedule.LightStart = new TimeOnly(6, 5);
        service.Settings.Schedule.DarkStart = new TimeOnly(19, 30);

        service.SaveNow();

        string json = File.ReadAllText(_location.SettingsFile);
        Assert.Contains("\"lightStart\": \"06:05\"", json, StringComparison.Ordinal);
        Assert.Contains("\"darkStart\": \"19:30\"", json, StringComparison.Ordinal);
        Assert.False(File.Exists(_location.TempFile));
    }

    [Fact]
    public void SaveNow_ThenLoad_RoundTripsEverySection()
    {
        DateTime until = new(2026, 7, 26, 16, 31, 0, DateTimeKind.Utc);

        using (SettingsService writer = CreateService())
        {
            writer.Load();
            writer.Settings.Schedule.Enabled = true;
            writer.Settings.Schedule.LightStart = new TimeOnly(22, 0);
            writer.Settings.Schedule.DarkStart = new TimeOnly(6, 0);
            writer.Settings.Widget.Left = 1316;
            writer.Settings.Widget.Top = 623;
            writer.Settings.Widget.Topmost = true;
            writer.Settings.Widget.Opacity = 0.75;
            writer.Settings.System.Autostart = true;
            writer.Settings.System.Hotkey = "Ctrl+Shift+L";
            writer.Settings.State.ManualOverrideUntilUtc = until;
            writer.SaveNow();
        }

        using SettingsService reader = CreateService();
        reader.Load();

        Assert.True(reader.Settings.Schedule.Enabled);
        Assert.Equal(new TimeOnly(22, 0), reader.Settings.Schedule.LightStart);
        Assert.Equal(new TimeOnly(6, 0), reader.Settings.Schedule.DarkStart);
        Assert.Equal(1316, reader.Settings.Widget.Left);
        Assert.Equal(623, reader.Settings.Widget.Top);
        Assert.True(reader.Settings.Widget.Topmost);
        Assert.Equal(0.75, reader.Settings.Widget.Opacity);
        Assert.True(reader.Settings.System.Autostart);
        Assert.Equal("Ctrl+Shift+L", reader.Settings.System.Hotkey);
        Assert.Equal(until, reader.Settings.State.ManualOverrideUntilUtc);
    }

    [Fact]
    public void SaveNow_RaisesChanged()
    {
        using SettingsService service = CreateService();
        service.Load();

        int raised = 0;
        service.Changed += (_, _) => raised++;

        service.SaveNow();

        Assert.Equal(1, raised);
    }

    [Theory]
    [InlineData("08:00")]
    [InlineData("00:00")]
    [InlineData("23:59")]
    public void TimeOnlyConverter_RoundTripsRegardlessOfCurrentCulture(string value)
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            // A culture with a different time separator must not change the stored format.
            CultureInfo.CurrentCulture = new CultureInfo("uk-UA");

            using SettingsService service = CreateService();
            service.Load();
            service.Settings.Schedule.LightStart = TimeOnly.ParseExact(
                value,
                "HH:mm",
                CultureInfo.InvariantCulture);
            service.SaveNow();

            Assert.Contains($"\"lightStart\": \"{value}\"", File.ReadAllText(_location.SettingsFile), StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    private SettingsService CreateService() =>
        new(NullLogger<SettingsService>.Instance, _location);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // A leftover temp directory is harmless.
        }
    }
}
