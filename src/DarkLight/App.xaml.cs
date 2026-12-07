using System.Windows;
using System.Windows.Threading;
using DarkLight.Core;
using DarkLight.Interop;
using DarkLight.Services;
using DarkLight.Themes;
using DarkLight.ViewModels;
using DarkLight.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace DarkLight;

public partial class App : Application
{
    private const int SecondInstanceExitCode = 0;

    /// <summary>How long a freshly updated instance waits for the previous one to exit (FR-64).</summary>
    private static readonly TimeSpan UpdatedInstanceWait = TimeSpan.FromSeconds(10);

    private IHost? _host;
    private SingleInstanceGuard? _guard;
    private TrayIconView? _trayIcon;
    private WidgetWindow? _widget;
    private ILogger<App>? _logger;
    private StartupOptions _options = new(Minimized: false, Updated: false);

    protected override void OnStartup(StartupEventArgs e)
    {
        // Closing the last window must never end the process: the tray icon is the real lifetime owner.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _options = StartupOptions.Parse(e.Args);

        ConfigureSerilog();
        RegisterExceptionHandlers();

        // The guard runs before the host so a second instance exits without paying for DI startup.
        _guard = new SingleInstanceGuard(new SerilogLoggerFactory(Log.Logger).CreateLogger<SingleInstanceGuard>());
        if (!_guard.TryAcquire(_options.Updated ? UpdatedInstanceWait : TimeSpan.Zero))
        {
            _guard.Dispose();
            _guard = null;
            Log.CloseAndFlush();
            Shutdown(SecondInstanceExitCode);
            return;
        }

        _guard.SecondInstanceStarted += OnSecondInstanceStarted;

        _host = BuildHost(_guard);
        _logger = _host.Services.GetRequiredService<ILogger<App>>();

        // Leftovers of a previous update: the replaced exe (.old) or an interrupted download (.new).
        ExeReplacer.CleanUp(_host.Services.GetRequiredService<UpdateOptions>().ExecutablePath, _logger);

        // Settings first: the schedule's start-up catch-up runs inside Host.Start() and needs them.
        _host.Services.GetRequiredService<ISettingsService>().Load();

        // Colour dictionary before any window is built, so nothing flashes in the wrong theme.
        IThemeService themeService = _host.Services.GetRequiredService<IThemeService>();
        _host.Services.GetRequiredService<ThemeResourceManager>().Apply(themeService.CurrentTheme);

        // The tray icon is created as early as possible: it is the only thing the user can see (NFR-4).
        _trayIcon = _host.Services.GetRequiredService<TrayIconView>();
        _trayIcon.ForceCreate();
        _host.Services.GetRequiredService<TrayViewModel>().ExitRequested += OnExitRequested;

        _host.Start();

        _widget = _host.Services.GetRequiredService<WidgetWindow>();
        if (_host.Services.GetRequiredService<ISettingsService>().Settings.Widget.Visible)
        {
            _widget.Show();
        }

        // Started by hand rather than by the autostart entry, so show the settings window (FR-44).
        if (!_options.Minimized)
        {
            _host.Services.GetRequiredService<IWindowManager>().ShowSettings();
        }

        _logger.LogInformation(
            "Dark-Light started (minimized: {Minimized}, version: {Version}).",
            _options.Minimized,
            typeof(App).Assembly.GetName().Version);

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _logger?.LogInformation("Dark-Light is shutting down (exit code: {ExitCode}).", e.ApplicationExitCode);

        if (_host is not null)
        {
            _host.Services.GetRequiredService<ISettingsService>().SaveNow();
            _host.Services.GetRequiredService<TrayViewModel>().ExitRequested -= OnExitRequested;
        }

        _host?.Services.GetRequiredService<IWindowManager>().CloseAll();

        _widget?.CloseForShutdown();
        _widget = null;

        // Removes the icon from the notification area; without this it lingers until hovered (FR-48).
        _trayIcon?.Dispose();
        _trayIcon = null;

        if (_host is not null)
        {
            _host.StopAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            _host.Dispose();
            _host = null;
        }

        // Released last: an updated instance waits on this mutex and must not start (settings, hotkey,
        // tray icon) while this one is still tearing down. Still on the UI thread, which owns the mutex.
        if (_guard is not null)
        {
            _guard.SecondInstanceStarted -= OnSecondInstanceStarted;
            _guard.Dispose();
            _guard = null;
        }

        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private static IHost BuildHost(SingleInstanceGuard guard)
    {
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();

        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(Log.Logger, dispose: false);
        builder.Logging.AddDebug();

        builder.Services.AddSingleton<IHostLifetime, WpfHostLifetime>();
        builder.Services.AddSingleton(guard);
        builder.Services.AddSingleton(SettingsFileLocation.Default);
        builder.Services.AddSingleton<ISettingsService, SettingsService>();
        builder.Services.AddSingleton<IThemeService, ThemeService>();
        builder.Services.AddSingleton<ScheduleService>();
        builder.Services.AddSingleton<IScheduleService>(sp => sp.GetRequiredService<ScheduleService>());
        builder.Services.AddHostedService(sp => sp.GetRequiredService<ScheduleService>());
        builder.Services.AddSingleton<IAutostartService, AutostartService>();
        builder.Services.AddSingleton(UpdateOptions.Default);

        // Resolved only when the update window opens, so no HttpClient exists before the user asks (FR-60).
        builder.Services.AddSingleton<IUpdateService>(sp =>
        {
            UpdateOptions options = sp.GetRequiredService<UpdateOptions>();
            return new UpdateService(
                UpdateService.CreateHttpClient(options.CurrentVersion),
                options,
                sp.GetRequiredService<ILogger<UpdateService>>());
        });
        builder.Services.AddSingleton<HotKeyManager>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<HotKeyManager>());
        builder.Services.AddSingleton<IWindowManager, WindowManager>();
        builder.Services.AddSingleton<ThemeResourceManager>();
        builder.Services.AddTransient<SettingsViewModel>();
        builder.Services.AddTransient<SettingsWindow>();
        builder.Services.AddTransient<AboutWindow>();
        builder.Services.AddTransient<UpdateViewModel>();
        builder.Services.AddTransient<UpdateWindow>();
        builder.Services.AddSingleton<TrayViewModel>();
        builder.Services.AddSingleton<TrayIconView>();
        builder.Services.AddSingleton<WidgetViewModel>();
        builder.Services.AddSingleton<WidgetWindow>();

        return builder.Build();
    }

    private static void ConfigureSerilog()
    {
#if DEBUG
        const LogEventLevel minimumLevel = LogEventLevel.Debug;
#else
        const LogEventLevel minimumLevel = LogEventLevel.Information;
#endif

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Is(minimumLevel)
            .WriteTo.File(
                AppPaths.LogFileTemplate,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                fileSizeLimitBytes: 1024 * 1024,
                rollOnFileSizeLimit: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    private void RegisterExceptionHandlers()
    {
        // NFR-9: a crash on the UI thread is logged and swallowed — the tray icon must survive it.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Fatal(e.Exception, "Unhandled exception on the UI thread.");
        e.Handled = true;
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unobserved task exception.");
        e.SetObserved();
    }

    private static void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        // On .NET 5+ this event cannot be cancelled: the process terminates regardless. Log and flush.
        Log.Fatal(e.ExceptionObject as Exception, "Unhandled exception; the process is terminating.");
        Log.CloseAndFlush();
    }

    private void OnExitRequested(object? sender, EventArgs e)
    {
        _logger?.LogInformation("Exit requested from the tray menu.");
        Shutdown(0);
    }

    private void OnSecondInstanceStarted(object? sender, EventArgs e)
    {
        // Raised on the guard's listener thread.
        Dispatcher.BeginInvoke(() =>
        {
            _logger?.LogInformation("A second instance signalled this one.");

            // Show the widget when it is enabled; otherwise fall back to the settings window, which is
            // what a bare double click on the .exe means (FR-44).
            if (_host?.Services.GetRequiredService<ISettingsService>().Settings.Widget.Visible == true)
            {
                _widget?.ShowAndActivate();
            }
            else
            {
                _host?.Services.GetRequiredService<IWindowManager>().ShowSettings();
            }
        });
    }
}
