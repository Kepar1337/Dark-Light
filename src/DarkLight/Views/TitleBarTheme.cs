using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using DarkLight.Interop;

namespace DarkLight.Views;

/// <summary>
/// Paints a window's title bar to match the current theme. WPF leaves the non-client area to the
/// system, so without this a dark window keeps a light caption and vice versa.
/// </summary>
internal static class TitleBarTheme
{
    public static void Apply(Window window, ThemeMode mode)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        int useDark = mode == ThemeMode.Dark ? 1 : 0;

        try
        {
            NativeMethods.DwmSetWindowAttribute(
                handle,
                NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE,
                ref useDark,
                sizeof(int));
        }
        catch (DllNotFoundException)
        {
            // dwmapi is present on every supported build; ignore anyway rather than crash the window.
        }
        catch (EntryPointNotFoundException)
        {
        }
    }
}
