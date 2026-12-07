using System.Windows.Threading;
using DarkLight.Core;
using DarkLight.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32;

namespace DarkLight.Tests;

/// <summary>
/// The shell can miss the WM_SETTINGCHANGE broadcast when the theme is applied in the first moments
/// after the machine wakes up. The registry then holds the new theme while Explorer keeps painting the
/// old one, and nothing repeats the broadcast because the theme already "matches" the schedule.
/// </summary>
public sealed class ScheduleServiceWakeTests : IDisposable
{
    private static readonly TimeSpan ShortDelay = TimeSpan.FromMilliseconds(50);

    private readonly FakeThemeService _theme = new();
    private readonly FakeSettingsService _settings = new();
    private readonly ScheduleService _service;

    public ScheduleServiceWakeTests()
    {
        _service = new ScheduleService(_theme, _settings, NullLogger<ScheduleService>.Instance)
        {
            ShellRefreshDelay = ShortDelay,
        };
    }

    [Fact]
    public void Resume_RebroadcastsTheThemeAfterADelay()
    {
        _service.OnPowerModeChanged(this, new PowerModeChangedEventArgs(PowerModes.Resume));

        Assert.Equal(0, _theme.RebroadcastCount);
        PumpDispatcher(ShortDelay * 6);
        Assert.Equal(1, _theme.RebroadcastCount);
    }

    [Fact]
    public void SessionUnlock_RebroadcastsTheThemeAfterADelay()
    {
        _service.OnSessionSwitch(this, new SessionSwitchEventArgs(SessionSwitchReason.SessionUnlock));

        PumpDispatcher(ShortDelay * 6);
        Assert.Equal(1, _theme.RebroadcastCount);
    }

    [Fact]
    public void WakeSignalsArrivingTogether_RebroadcastOnce()
    {
        _service.OnTimerTick(30_000);
        _service.OnTimerTick(30_000 + (long)TimeSpan.FromHours(8).TotalMilliseconds);
        _service.OnPowerModeChanged(this, new PowerModeChangedEventArgs(PowerModes.Resume));
        _service.OnSessionSwitch(this, new SessionSwitchEventArgs(SessionSwitchReason.SessionUnlock));

        PumpDispatcher(ShortDelay * 6);
        Assert.Equal(1, _theme.RebroadcastCount);
    }

    [Fact]
    public void RegularTimerTick_DoesNotRebroadcast()
    {
        _service.OnTimerTick(30_000);
        _service.OnTimerTick(60_000);

        PumpDispatcher(ShortDelay * 6);
        Assert.Equal(0, _theme.RebroadcastCount);
    }

    [Theory]
    [InlineData(0, 30_000, false)]
    [InlineData(0, 45_000, false)]
    [InlineData(0, 60_000, false)]
    [InlineData(0, 60_001, true)]
    [InlineData(1_000, 28_801_000, true)]   // eight hours of sleep
    public void IsLateTick_FlagsTicksThatCameAfterASleep(long previousMs, long nowMs, bool expected)
    {
        Assert.Equal(expected, ScheduleService.IsLateTick(previousMs, nowMs));
    }

    public void Dispose() => _service.Dispose();

    private static void PumpDispatcher(TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var stop = new DispatcherTimer(DispatcherPriority.Send) { Interval = duration };
        stop.Tick += (_, _) =>
        {
            stop.Stop();
            frame.Continue = false;
        };
        stop.Start();
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeThemeService : IThemeService
    {
        public int RebroadcastCount { get; private set; }

        public event EventHandler<ThemeChangedEventArgs>? ThemeChanged
        {
            add { }
            remove { }
        }

        public event EventHandler<ThemeApplyFailedEventArgs>? ApplyFailed
        {
            add { }
            remove { }
        }

        public ThemeMode CurrentTheme => ThemeMode.Light;

        public ThemeMode ReadFromRegistry() => CurrentTheme;

        public bool IsSystemAreaLight() => true;

        public bool Apply(ThemeMode mode, ApplySource source) => true;

        public bool Toggle(ApplySource source) => true;

        public void SyncFromRegistry()
        {
        }

        public void Rebroadcast() => RebroadcastCount++;
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public event EventHandler? Changed
        {
            add { }
            remove { }
        }

        // Schedule off: the wake rebroadcast must not depend on the schedule deciding to switch.
        public AppSettings Settings { get; } = new();

        public void Load()
        {
        }

        public void Save()
        {
        }

        public void SaveNow()
        {
        }
    }
}
