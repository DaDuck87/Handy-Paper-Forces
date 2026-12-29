using MettleShopManager.Models;
using MettleShopManager.Services;
using Xunit;

namespace MettleShopManager.Tests;

/// <summary>Overtime is over 40 hours per workweek (Sunday to Saturday), not per pay period.</summary>
public class PayrollHoursTests
{
    private static readonly DateTime Sun = new(2026, 11, 1);   // a Sunday

    private static TimeClockEntry Day(int day, decimal hours) => new() { ClockIn = Sun.AddDays(day).AddHours(8), ManualHours = hours };
    /// <summary>Monday to Friday of the week that starts <paramref name="week"/> weeks after Sun.</summary>
    private static IEnumerable<TimeClockEntry> Week(int week, decimal perDay) => Enumerable.Range(1, 5).Select(d => Day(week * 7 + d, perDay));
    private static (decimal, decimal) Split(IEnumerable<TimeClockEntry> t, int from, int to) => PayrollHours.Split(t, Sun.AddDays(from), Sun.AddDays(to));

    [Fact]
    public void Two_forty_hour_weeks_have_no_overtime() => Assert.Equal((80m, 0m), Split(Week(0, 8).Concat(Week(1, 8)), 0, 13));

    [Fact]
    public void A_short_week_doesnt_cancel_a_long_one() => Assert.Equal((70m, 10m), Split(Week(0, 10).Concat(Week(1, 6)), 0, 13));

    [Fact]
    public void One_week_run_is_as_before() => Assert.Equal((40m, 5m), Split(Week(0, 9), 0, 6));

    [Fact]
    public void Weeks_run_sunday_to_saturday()
    {
        Assert.Equal(Sun, PayrollHours.WeekOf(Sun.AddDays(6).AddHours(23)));
        Assert.Equal(Sun.AddDays(7), PayrollHours.WeekOf(Sun.AddDays(7)));
        // Saturday belongs to the week before it, Sunday to the week after.
        Assert.Equal((80m, 4m), Split(Week(0, 8).Concat(Week(1, 8)).Append(Day(6, 4)), 0, 13));
        Assert.Equal((44m, 0m), Split(Week(0, 8).Append(Day(7, 4)), 0, 13));
    }

    [Fact]
    public void A_week_split_between_two_periods_pays_each_hour_once()
    {
        var t = Week(0, 10).ToList();                            // 50 hours, Monday to Friday
        Assert.Equal((30m, 0m), Split(t, -10, 3));               // period ends Wednesday
        Assert.Equal((10m, 10m), Split(t, 4, 17));               // next one starts Thursday
        Assert.Equal((0m, 10m), Split(t, 5, 18));                // 40 already worked before the period
    }

    [Fact]
    public void Open_and_out_of_range_entries_are_ignored()
    {
        var open = new TimeClockEntry { ClockIn = Sun.AddDays(2) };
        var clocked = new TimeClockEntry { ClockIn = Sun.AddDays(6).AddHours(20), ClockOut = Sun.AddDays(7).AddHours(4) };   // counts on Saturday
        Assert.Equal((40m, 8m), Split(Week(0, 8).Append(open).Append(clocked).Append(Day(-1, 9)).Append(Day(14, 9)), 0, 13));
    }
}
