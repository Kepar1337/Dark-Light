using System.Windows.Input;
using DarkLight.Interop;

namespace DarkLight.Tests;

public class HotKeyParsingTests
{
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;

    [Theory]
    [InlineData("Ctrl+Alt+D", ModControl | ModAlt, Key.D)]
    [InlineData("ctrl+alt+d", ModControl | ModAlt, Key.D)]
    [InlineData("Control+Shift+L", ModControl | ModShift, Key.L)]
    [InlineData("Win+Alt+T", ModWin | ModAlt, Key.T)]
    [InlineData(" Ctrl + F9 ", ModControl, Key.F9)]
    public void TryParse_AcceptsValidCombinations(string text, uint expectedModifiers, Key expectedKey)
    {
        Assert.True(HotKeyManager.TryParse(text, out uint modifiers, out uint virtualKey));

        // MOD_NOREPEAT is mandatory (FR-46): without it, holding the key produces a flood of WM_HOTKEY.
        Assert.Equal(expectedModifiers | ModNoRepeat, modifiers);
        Assert.Equal((uint)KeyInterop.VirtualKeyFromKey(expectedKey), virtualKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("D")]                 // no modifier
    [InlineData("Ctrl+")]             // no key
    [InlineData("Ctrl+Alt+NotAKey")]
    [InlineData("Meta+Alt+D")]        // unknown modifier
    public void TryParse_RejectsInvalidInput(string? text)
    {
        Assert.False(HotKeyManager.TryParse(text, out uint modifiers, out uint virtualKey));
        Assert.Equal(0u, modifiers);
        Assert.Equal(0u, virtualKey);
    }
}
