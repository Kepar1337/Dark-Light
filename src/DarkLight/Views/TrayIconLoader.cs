using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkLight.Core;
using DarkLight.Interop;

namespace DarkLight.Views;

/// <summary>
/// Picks the tray icon asset and, inside it, the frame that matches the notification area at the
/// current system DPI. Scaling a 32 px glyph down to 16 px would blur the one-pixel strokes.
/// </summary>
internal static class TrayIconLoader
{
    private const int BaseIconSize = 16;

    public static ImageSource Load(ThemeMode theme, bool systemAreaIsLight)
    {
        // Dark glyph on a light notification area and vice versa (FR-15). Windows 11 lets the two
        // registry values diverge in "Custom" colour mode, so the glyph and the tray brightness are
        // chosen independently.
        string tint = systemAreaIsLight ? "light" : "dark";
        string glyph = theme == ThemeMode.Light ? "sun" : "moon";

        var uri = new Uri($"pack://application:,,,/Assets/tray-{tint}-{glyph}.ico", UriKind.Absolute);
        BitmapDecoder decoder = BitmapDecoder.Create(uri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

        int target = (int)Math.Round(BaseIconSize * GetSystemDpiScale());

        BitmapFrame frame = decoder.Frames
            .OrderBy(f => Math.Abs(f.PixelWidth - target))
            .First();

        frame.Freeze();
        return frame;
    }

    private static double GetSystemDpiScale()
    {
        try
        {
            uint dpi = NativeMethods.GetDpiForSystem();
            return dpi == 0 ? 1.0 : dpi / 96.0;
        }
        catch (EntryPointNotFoundException)
        {
            return 1.0;
        }
    }
}
