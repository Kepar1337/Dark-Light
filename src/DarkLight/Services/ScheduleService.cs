using System.Windows;
using System.Windows.Threading;
using DarkLight.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace DarkLight.Services;

/// <summary>
/// Applies the theme the clock calls for (FR-20…FR-26) and keeps out of the user's way through the
/// manual-override rule in SPEC §7.2.
/// </summary>
internal sealed class ScheduleService : IScheduleService, IHostedService, IDisposable
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(30);

    private readonly IThemeService _themeService;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<ScheduleService> _logger;

    private DispatcherTimer? _timer;
    private DispatcherTimer? _shellRefreshTimer;
    private long _lastTimerTickMs;
    private bool _ticking;
    private bool _invalidScheduleReported;

    public ScheduleService(
        IThemeService themeService,
        ISettingsService settingsService,
        ILogger<ScheduleService> logger)
    {
        _themeService = themeService;
        _settingsService = settingsService;
        _logger = logger;
    }

    /// <summary>
    /// How long after a wake-up the theme broadcast is repeated. Right after resume Explorer can still
    /// be unresponsive and miss the broadcast; a few seconds later it is reliably back.
    /// </summary>
    internal TimeSpan ShellRefreshDelay { get; init; } = TimeSpan.FromSeconds(10);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _themeService.ThemeChanged += OnThemeChanged;
        _settingsService.Changed += OnSettingsChanged;

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.TimeChanged += OnTimeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;

        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TickInterval,
        };
        _lastTimerTickMs = Environment.TickCount64;
        _timer.Tick += (_, _) => OnTimerTick(Environment.TickCount64);
        _timer.Start();

        // Catch-up (FR-23): the very same tick, so a manual override that survived a reboot is honoured.
        Resync("startup");

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _themeService.ThemeChanged -= OnThemeChanged;
        _settingsService.Changed -= OnSettingsChanged;

        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.TimeChanged -= OnTimeChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;

        _timer?.Stop();
        _timer = null;

        _shellRefreshTimer?.Stop();
        _shellRefreshTimer = null;

        return Task.CompletedTask;
    }

    public void Resync(string reason)
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;

        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => Tick(reason));
            return;
        }

        Tick(reason);
    }

    /// <summary>
    /// A tick that arrives much later than the interval means the machine slept: the overdue timer
    /// fires in the first moments after resume, often before <c>PowerModeChanged</c> does.
    /// <see cref="Environment.TickCount64"/> keeps counting during sleep, which is what makes the gap visible.
    /// </summary>
    internal static bool IsLateTick(long previousMs, long nowMs) =>
        nowMs - previousMs > TickInterval.TotalMilliseconds * 2;

    internal void OnTimerTick(long nowMs)
    {
        long previousMs = _lastTimerTickMs;
        _lastTimerTickMs = nowMs;

        if (IsLateTick(previousMs, nowMs))
        {
            ResyncAfterWake("wake");
            return;
        }

        Tick("timer");
    }

    /// <summary>
    /// Runs the tick and then repeats the theme broadcast after <see cref="ShellRefreshDelay"/>. A theme
    /// applied while the system is still resuming can be written to the registry yet never reach
    /// Explorer, and the next ticks would not notice because the theme already matches the schedule.
    /// </summary>
    private void ResyncAfterWake(string reason)
    {
        Resync(reason);
        ScheduleShellRefresh();
    }

    private void ScheduleShellRefresh()
    {
        Dispatcher? dispatcher = Application.Current?.Dispatcher;

        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(ScheduleShellRefresh);
            return;
        }

        if (_shellRefreshTimer is null)
        {
            _shellRefreshTimer = new DispatcherTimer(DispatcherPriority.Background);
            _shellRefreshTimer.Tick += OnShellRefreshTimerTick;
        }

        // Restarted rather than stacked: a late tick, Resume and unlock often arrive within seconds.
        _shellRefreshTimer.Stop();
        _shellRefreshTimer.Interval = ShellRefreshDelay;
        _shellRefreshTimer.Start();
    }

    private void OnShellRefreshTimerTick(object? sender, EventArgs e)
    {
        _shellRefreshTimer?.Stop();

        try
        {
            _themeService.Rebroadcast();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Theme re-broadcast after wake failed.");
        }
    }

    private void Tick(string reason)
    {
        if (_ticking)
        {
            return;
        }

        _ticking = true;
        try
        {
            // Step 1 runs even with the schedule switched off, so the icon still follows an external
            // change if UserPreferenceChanged never arrived (FR-6).
            _themeService.SyncFromRegistry();

            ScheduleSettings schedule = _settingsService.Settings.Schedule;
            if (!schedule.Enabled)
            {
                return;
            }

            if (!schedule.IsValid)
            {
                if (!_invalidScheduleReported)
                {
                    _invalidScheduleReported = true;
                    _logger.LogWarning(
                        "The schedule is disabled: both boundaries are set to {Time}.",
                        schedule.LightStart);
                }

                return;
            }

            if (IsManualOverrideActive())
            {
                return;
            }

            ThemeMode expected = ScheduleCalculator.GetExpectedTheme(
                TimeOnly.FromDateTime(DateTime.Now),
                schedule.LightStart,
                schedule.DarkStart);

            if (expected == _themeService.CurrentTheme)
            {
                return;
            }

            _logger.LogInformation(
                "Schedule ({Reason}) is switching the theme to {Mode}.",
                reason,
                expected);

            if (_themeService.Apply(expected, ApplySource.Schedule))
            {
                _settingsService.Settings.State.LastAppliedByScheduleUtc = DateTime.UtcNow;
                _settingsService.Save();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Schedule tick ({Reason}) failed.", reason);
        }
        finally
        {
            _ticking = false;
        }
    }

    private bool IsManualOverrideActive()
    {
        AppStateSettings state = _settingsService.Settings.State;

        if (state.ManualOverrideUntilUtc is not DateTime until)
        {
            return false;
        }

        if (DateTime.UtcNow < until)
        {
            return true;
        }

        _logger.LogInformation("The manual override expired at {Until:u}; the schedule takes over again.", until);
        state.ManualOverrideUntilUtc = null;
        _settingsService.Save();
        return false;
    }

    private void OnThemeChanged(object? sender, ThemeChangedEventArgs e)
    {
        // A change made by the schedule itself must not arm an override, or the schedule would fall
        // silent after its first switch (§7.3).
        if (!e.Source.SetsManualOverride())
        {
            return;
        }

        ScheduleSettings schedule = _settingsService.Settings.Schedule;
        if (!schedule.IsActive)
        {
            return;
        }

        DateTime until = ScheduleCalculator
            .GetNextBoundary(DateTime.Now, schedule.LightStart, schedule.DarkStart)
            .ToUniversalTime();

        _settingsService.Settings.State.ManualOverrideUntilUtc = until;

        // Written straight away: the override has to survive an abrupt shutdown to satisfy FR-23.
        _settingsService.SaveNow();

        _logger.LogInformation(
            "Manual change to {Mode} ({Source}); the schedule stays silent until {Until:u}.",
            e.Mode,
            e.Source,
            until);
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        _invalidScheduleReported = false;
        Resync("settings changed");
    }

    internal void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            ResyncAfterWake("resume");
        }
    }

    private void OnTimeChanged(object? sender, EventArgs e) => Resync("system time changed");

    internal void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.SessionLogon)
        {
            ResyncAfterWake("session unlock");
        }
    }

    public void Dispose()
    {
        _timer?.Stop();
        _shellRefreshTimer?.Stop();
    }
}
