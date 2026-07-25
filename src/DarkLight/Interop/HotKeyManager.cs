using System.Windows.Input;
using System.Windows.Interop;
using DarkLight.Core;
using DarkLight.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DarkLight.Interop;

/// <summary>
/// Owns the global hotkey (FR-46). It creates its own message-only window rather than borrowing one
/// from the UI: the widget can be hidden or closed, and the tray icon has no usable HWND.
/// </summary>
public sealed class HotKeyManager : IHostedService, IDisposable
{
    private const int HotKeyId = 0xD140;

    private readonly IThemeService _themeService;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<HotKeyManager> _logger;

    private HwndSource? _source;
    private bool _registered;

    public HotKeyManager(
        IThemeService themeService,
        ISettingsService settingsService,
        ILogger<HotKeyManager> logger)
    {
        _themeService = themeService;
        _settingsService = settingsService;
        _logger = logger;
    }

    /// <summary>Non-null when the last registration attempt failed, for display in the settings window.</summary>
    public string? LastError { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _source = new HwndSource(new HwndSourceParameters("DarkLight.HotKey")
        {
            // HWND_MESSAGE: a message-only window, never shown and never in the taskbar.
            ParentWindow = new IntPtr(-3),
            Width = 0,
            Height = 0,
        });
        _source.AddHook(OnWindowMessage);

        _settingsService.Changed += OnSettingsChanged;
        Reapply();

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _settingsService.Changed -= OnSettingsChanged;
        Unregister();

        if (_source is not null)
        {
            _source.RemoveHook(OnWindowMessage);
            _source.Dispose();
            _source = null;
        }

        return Task.CompletedTask;
    }

    /// <summary>Re-reads the settings and re-registers the hotkey. Safe to call repeatedly.</summary>
    public void Reapply()
    {
        Unregister();
        LastError = null;

        SystemSettings system = _settingsService.Settings.System;
        if (!system.HotkeyEnabled)
        {
            return;
        }

        if (_source is null)
        {
            return;
        }

        if (!TryParse(system.Hotkey, out uint modifiers, out uint virtualKey))
        {
            LastError = "не вдалося розпізнати комбінацію";
            _logger.LogWarning("The hotkey {Hotkey} could not be parsed.", system.Hotkey);
            return;
        }

        if (!NativeMethods.RegisterHotKey(_source.Handle, HotKeyId, modifiers, virtualKey))
        {
            LastError = "клавіша зайнята іншою програмою";
            _logger.LogWarning(
                "Failed to register the hotkey {Hotkey}; it is most likely taken by another application.",
                system.Hotkey);
            return;
        }

        _registered = true;
        _logger.LogInformation("Global hotkey {Hotkey} registered.", system.Hotkey);
    }

    private void Unregister()
    {
        if (!_registered || _source is null)
        {
            return;
        }

        NativeMethods.UnregisterHotKey(_source.Handle, HotKeyId);
        _registered = false;
    }

    private void OnSettingsChanged(object? sender, EventArgs e) =>
        _source?.Dispatcher.BeginInvoke(Reapply);

    private IntPtr OnWindowMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != NativeMethods.WM_HOTKEY || wParam.ToInt32() != HotKeyId)
        {
            return IntPtr.Zero;
        }

        handled = true;
        _themeService.Toggle(ApplySource.User);
        return IntPtr.Zero;
    }

    /// <summary>
    /// Parses strings such as <c>"Ctrl+Alt+D"</c>. MOD_NOREPEAT is always added: without it, holding the
    /// key down floods the window with WM_HOTKEY and writes the registry dozens of times a second.
    /// </summary>
    public static bool TryParse(string? text, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return false;
        }

        // Accumulated locally so a failure halfway through leaves both outputs at zero.
        uint parsedModifiers = 0;

        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl" or "control":
                    parsedModifiers |= NativeMethods.MOD_CONTROL;
                    break;
                case "alt":
                    parsedModifiers |= NativeMethods.MOD_ALT;
                    break;
                case "shift":
                    parsedModifiers |= NativeMethods.MOD_SHIFT;
                    break;
                case "win":
                    parsedModifiers |= NativeMethods.MOD_WIN;
                    break;
                default:
                    return false;
            }
        }

        if (!Enum.TryParse(parts[^1], ignoreCase: true, out Key key))
        {
            return false;
        }

        uint parsedKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (parsedKey == 0)
        {
            return false;
        }

        modifiers = parsedModifiers | NativeMethods.MOD_NOREPEAT;
        virtualKey = parsedKey;
        return true;
    }

    public void Dispose() => StopAsync(CancellationToken.None).GetAwaiter().GetResult();
}
