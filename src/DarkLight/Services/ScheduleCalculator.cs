using DarkLight.Core;

namespace DarkLight.Services;

/// <summary>
/// Pure schedule arithmetic (SPEC §7.1). No dependencies and no clock of its own, so every branch is
/// reachable from tests.
/// </summary>
public static class ScheduleCalculator
{
    /// <summary>The theme that should be active at <paramref name="now"/>. Boundaries are inclusive.</summary>
    /// <exception cref="ArgumentException">
    /// Both boundaries are the same time, which leaves no light or dark period at all (FR-26).
    /// </exception>
    public static ThemeMode GetExpectedTheme(TimeOnly now, TimeOnly lightStart, TimeOnly darkStart)
    {
        if (lightStart == darkStart)
        {
            throw new ArgumentException(
                "The light and dark boundaries must differ.",
                nameof(lightStart));
        }

        bool isLight = lightStart < darkStart
            ? now >= lightStart && now < darkStart      // light period inside one day
            : now >= lightStart || now < darkStart;     // light period crosses midnight

        return isLight ? ThemeMode.Light : ThemeMode.Dark;
    }

    /// <summary>
    /// The first schedule boundary strictly after <paramref name="now"/>, in local time.
    /// </summary>
    public static DateTime GetNextBoundary(DateTime now, TimeOnly lightStart, TimeOnly darkStart)
    {
        if (lightStart == darkStart)
        {
            throw new ArgumentException(
                "The light and dark boundaries must differ.",
                nameof(lightStart));
        }

        DateTime next = NextOccurrence(now, lightStart);
        DateTime dark = NextOccurrence(now, darkStart);

        return dark < next ? dark : next;
    }

    /// <summary>The next boundary together with the theme that takes effect there — used by the tooltip.</summary>
    public static (DateTime At, ThemeMode Mode) GetNextTransition(
        DateTime now,
        TimeOnly lightStart,
        TimeOnly darkStart)
    {
        DateTime at = GetNextBoundary(now, lightStart, darkStart);
        return (at, GetExpectedTheme(TimeOnly.FromDateTime(at), lightStart, darkStart));
    }

    private static DateTime NextOccurrence(DateTime now, TimeOnly time)
    {
        DateTime candidate = now.Date.Add(time.ToTimeSpan());
        return candidate > now ? candidate : candidate.AddDays(1);
    }
}
