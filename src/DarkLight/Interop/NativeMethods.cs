using System.Runtime.InteropServices;

namespace DarkLight.Interop;

internal static class NativeMethods
{
    internal const int WM_SETTINGCHANGE = 0x001A;
    internal static readonly IntPtr HWND_BROADCAST = new(0xFFFF);
    internal const uint SMTO_ABORTIFHUNG = 0x0002;
    internal const string ImmersiveColorSet = "ImmersiveColorSet";

    /// <summary>Broadcast timeout in milliseconds (FR-3): a hung window must not stall the UI thread.</summary>
    internal const uint BroadcastTimeoutMs = 100;

    internal const int WM_HOTKEY = 0x0312;
    internal const uint MOD_ALT = 0x0001;
    internal const uint MOD_CONTROL = 0x0002;
    internal const uint MOD_SHIFT = 0x0004;
    internal const uint MOD_WIN = 0x0008;

    /// <summary>
    /// Mandatory for the global hotkey (FR-46). Without it, holding the key down produces a stream of
    /// WM_HOTKEY messages and dozens of registry writes per second.
    /// </summary>
    internal const uint MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    internal static extern IntPtr SendMessageTimeout(
        IntPtr hWnd,
        uint Msg,
        IntPtr wParam,
        string lParam,
        uint fuFlags,
        uint uTimeout,
        out IntPtr lpdwResult);

    /// <summary>
    /// System DPI, used to pick the tray icon frame that matches the notification area (NFR-7).
    /// Available since Windows 10 1607, which is below the supported floor.
    /// </summary>
    [DllImport("user32.dll")]
    internal static extern uint GetDpiForSystem();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    /// <summary>Paints the title bar dark. Windows 10 2004+; earlier builds just return an error.</summary>
    internal const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

    [DllImport("dwmapi.dll")]
    internal static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int attribute,
        ref int pvAttribute,
        int cbAttribute);
}
