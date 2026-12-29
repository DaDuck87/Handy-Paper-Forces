using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Models;

namespace MettleShopManager.Services;

/// <summary>
/// Splits recorded time into regular and overtime hours for a pay period. Overtime is what's over 40 hours
/// in one workweek, Sunday through Saturday, whatever the length of the pay period. A shift counts on the
/// day it starts. When a workweek began before the pay period, its earlier hours use up part of the 40,
/// so each hour over 40 is overtime in the pay period it was worked in.
/// </summary>
public static class PayrollHours
{
    public const DayOfWeek WeekStart = DayOfWeek.Sunday;
    public const decimal WeeklyLimit = 40m;

    /// <summary>First day of the workweek a date is in.</summary>
    public static DateTime WeekOf(DateTime day) => day.Date.AddDays(-(((int)day.DayOfWeek - (int)WeekStart + 7) % 7));

    /// <summary>One employee's hours for the period. <paramref name="entries"/> must go back to
    /// <see cref="WeekOf"/> the period's first day; entries outside that range are ignored.</summary>
    public static (decimal Regular, decimal Overtime) Split(IEnumerable<TimeClockEntry> entries, DateTime periodStart, DateTime periodEnd)
    {
        decimal regular = 0, overtime = 0;
        var from = WeekOf(periodStart);
        foreach (var week in entries.Where(t => !t.IsOpen && t.ClockIn.Date >= from && t.ClockIn.Date <= periodEnd.Date).GroupBy(t => WeekOf(t.ClockIn)))
        {
            var before = week.Where(t => t.ClockIn.Date < periodStart.Date).Sum(t => t.Hours);
            var hours = week.Where(t => t.ClockIn.Date >= periodStart.Date).Sum(t => t.Hours);
            var reg = Math.Min(hours, Math.Max(WeeklyLimit - before, 0m));
            regular += reg;
            overtime += hours - reg;
        }
        return (regular, overtime);
    }
}
