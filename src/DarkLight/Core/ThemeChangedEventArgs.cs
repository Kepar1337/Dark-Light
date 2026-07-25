namespace DarkLight.Core;

public sealed class ThemeChangedEventArgs(ThemeMode mode, ApplySource source) : EventArgs
{
    public ThemeMode Mode { get; } = mode;

    public ApplySource Source { get; } = source;
}

public sealed class ThemeApplyFailedEventArgs(ThemeMode mode, Exception exception) : EventArgs
{
    public ThemeMode Mode { get; } = mode;

    public Exception Exception { get; } = exception;
}
