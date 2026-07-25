using System.Globalization;
using DarkLight.Core;
using DarkLight.Services;

namespace DarkLight.Tests;

public class ScheduleCalculatorTests
{
    // The table from SPEC §7.1.
    [Theory]
    [InlineData("09:00", "08:00", "20:00", ThemeMode.Light)]
    [InlineData("21:00", "08:00", "20:00", ThemeMode.Dark)]
    [InlineData("07:59", "08:00", "20:00", ThemeMode.Dark)]
    [InlineData("08:00", "08:00", "20:00", ThemeMode.Light)]  // boundary is inclusive
    [InlineData("20:00", "08:00", "20:00", ThemeMode.Dark)]   // boundary is inclusive
    [InlineData("23:30", "22:00", "06:00", ThemeMode.Light)]
    [InlineData("03:00", "22:00", "06:00", ThemeMode.Light)]
    [InlineData("07:00", "22:00", "06:00", ThemeMode.Dark)]
    [InlineData("00:00", "08:00", "20:00", ThemeMode.Dark)]
    public void GetExpectedTheme_ReturnsThemeForTimeOfDay(
        string now,
        string lightStart,
        string darkStart,
        ThemeMode expected)
    {
        ThemeMode actual = ScheduleCalculator.GetExpectedTheme(
            Time(now),
            Time(lightStart),
            Time(darkStart));

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("00:00")]
    [InlineData("12:34")]
    [InlineData("23:59")]
    public void GetExpectedTheme_ThrowsWhenBoundariesCoincide(string now)
    {
        Assert.Throws<ArgumentException>(() =>
            ScheduleCalculator.GetExpectedTheme(Time(now), Time("08:00"), Time("08:00")));
    }

    [Theory]
    // Daytime schedule: 08:00 light, 20:00 dark.
    [InlineData("2026-07-25 09:00", "08:00", "20:00", "2026-07-25 20:00")]
    [InlineData("2026-07-25 21:00", "08:00", "20:00", "2026-07-26 08:00")]
    [InlineData("2026-07-25 07:59", "08:00", "20:00", "2026-07-25 08:00")]
    // Exactly on a boundary: the next one is the following boundary, not this instant.
    [InlineData("2026-07-25 08:00", "08:00", "20:00", "2026-07-25 20:00")]
    [InlineData("2026-07-25 20:00", "08:00", "20:00", "2026-07-26 08:00")]
    [InlineData("2026-07-25 00:00", "08:00", "20:00", "2026-07-25 08:00")]
    // Night schedule: 22:00 light, 06:00 dark.
    [InlineData("2026-07-25 23:30", "22:00", "06:00", "2026-07-26 06:00")]
    [InlineData("2026-07-25 03:00", "22:00", "06:00", "2026-07-25 06:00")]
    [InlineData("2026-07-25 07:00", "22:00", "06:00", "2026-07-25 22:00")]
    public void GetNextBoundary_ReturnsFirstBoundaryStrictlyAfterNow(
        string now,
        string lightStart,
        string darkStart,
        string expected)
    {
        DateTime actual = ScheduleCalculator.GetNextBoundary(
            Moment(now),
            Time(lightStart),
            Time(darkStart));

        Assert.Equal(Moment(expected), actual);
    }

    [Fact]
    public void GetNextBoundary_ThrowsWhenBoundariesCoincide()
    {
        Assert.Throws<ArgumentException>(() =>
            ScheduleCalculator.GetNextBoundary(Moment("2026-07-25 12:00"), Time("08:00"), Time("08:00")));
    }

    [Theory]
    [InlineData("2026-07-25 09:00", "08:00", "20:00", "2026-07-25 20:00", ThemeMode.Dark)]
    [InlineData("2026-07-25 21:00", "08:00", "20:00", "2026-07-26 08:00", ThemeMode.Light)]
    [InlineData("2026-07-25 23:30", "22:00", "06:00", "2026-07-26 06:00", ThemeMode.Dark)]
    [InlineData("2026-07-25 07:00", "22:00", "06:00", "2026-07-25 22:00", ThemeMode.Light)]
    public void GetNextTransition_ReturnsBoundaryAndTheThemeItStarts(
        string now,
        string lightStart,
        string darkStart,
        string expectedAt,
        ThemeMode expectedMode)
    {
        (DateTime at, ThemeMode mode) = ScheduleCalculator.GetNextTransition(
            Moment(now),
            Time(lightStart),
            Time(darkStart));

        Assert.Equal(Moment(expectedAt), at);
        Assert.Equal(expectedMode, mode);
    }

    private static TimeOnly Time(string value) =>
        TimeOnly.ParseExact(value, "HH:mm", CultureInfo.InvariantCulture);

    private static DateTime Moment(string value) =>
        DateTime.ParseExact(value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
