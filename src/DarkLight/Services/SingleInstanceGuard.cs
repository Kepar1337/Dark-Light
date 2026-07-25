using System.Threading;
using Microsoft.Extensions.Logging;

namespace DarkLight.Services;

/// <summary>
/// Keeps a single instance per interactive session (FR-45).
/// <para>
/// The mutex is deliberately session-scoped (<c>Local\</c>, not <c>Global\</c>): the Windows theme is a
/// per-user setting, so under fast user switching or several RDP sessions every session needs its own
/// instance. A second instance signals the first one through a named event and exits with code 0.
/// </para>
/// </summary>
internal sealed class SingleInstanceGuard : IDisposable
{
    private const string MutexName = @"Local\DarkLight.SingleInstance";
    private const string SignalName = @"Local\DarkLight.ShowWidget";

    private readonly ILogger<SingleInstanceGuard> _logger;

    private Mutex? _mutex;
    private EventWaitHandle? _signal;
    private ManualResetEventSlim? _stop;
    private Thread? _listener;

    public SingleInstanceGuard(ILogger<SingleInstanceGuard> logger) => _logger = logger;

    /// <summary>Raised on a background thread when another instance asks this one to come forward.</summary>
    public event EventHandler? SecondInstanceStarted;

    /// <summary>
    /// Tries to become the primary instance.
    /// Returns <c>false</c> when another instance already owns the session; in that case the running
    /// instance has been signalled and the caller must shut down.
    /// </summary>
    public bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);

        if (!createdNew)
        {
            SignalPrimaryInstance();
            _mutex.Dispose();
            _mutex = null;
            return false;
        }

        StartListening();
        return true;
    }

    private void SignalPrimaryInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(SignalName, out EventWaitHandle? handle))
            {
                using (handle)
                {
                    handle.Set();
                }

                _logger.LogInformation("Another instance is already running; it has been signalled.");
            }
            else
            {
                // The primary instance is starting up or shutting down and has no signal handle yet.
                _logger.LogWarning("Another instance is running but its signal handle could not be opened.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to signal the running instance.");
        }
    }

    private void StartListening()
    {
        _signal = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, SignalName);
        _stop = new ManualResetEventSlim(false);

        _listener = new Thread(ListenLoop)
        {
            IsBackground = true,
            Name = "DarkLight.SingleInstanceListener",
        };
        _listener.Start();
    }

    private void ListenLoop()
    {
        WaitHandle[] handles = [_signal!, _stop!.WaitHandle];

        while (true)
        {
            int index = WaitHandle.WaitAny(handles);
            if (index != 0)
            {
                return;
            }

            _logger.LogInformation("A second instance was started; bringing this one forward.");
            SecondInstanceStarted?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        _stop?.Set();
        _listener?.Join(TimeSpan.FromSeconds(1));
        _listener = null;

        _signal?.Dispose();
        _signal = null;

        _stop?.Dispose();
        _stop = null;

        if (_mutex is not null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // Not owned (e.g. released twice) — nothing to do.
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }
}
