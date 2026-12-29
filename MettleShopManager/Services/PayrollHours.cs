using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

/// <summary>
/// Splits recorded time into regular and overtime hours for a pay period. Overtime is what's over 40 hours
/// in one pay week, whatever the length of the pay period. The financial team picks the day the pay week
/// starts (Payroll Runs page; Sunday unless changed). A shift counts on the day it starts. When a pay week began before the pay period, its earlier hours use up part of the 40,
/// so each hour over 40 is overtime in the pay period it was worked in.
/// </summary>
public static class PayrollHours
{
    public const decimal WeeklyLimit = 40m;

    /// <summary>The day the pay week starts.</summary>
    public static DayOfWeek WeekStart()
    {
        using var db = new AppDbContext();
        return db.Companies.Where(c => c.Id == 1).Select(c => c.PayWeekStart).FirstOrDefault();
    }

    /// <summary>Changes the day the pay week starts: Admins and roles with the Payroll Runs page. Saved payroll
    /// runs aren't touched. False if the signed-in person may not.</summary>
    public static bool SetWeekStart(DayOfWeek day)
    {
        if (!PageAccess.CanSeePayroll || !Enum.IsDefined(day)) return false;
        if (day == WeekStart()) return true;
        using var db = new AppDbContext();
        // Only this column, so it can't undo company settings someone else is saving.
        if (db.Companies.Where(c => c.Id == 1).ExecuteUpdate(s => s.SetProperty(c => c.PayWeekStart, day)) == 0)
        {
            db.Companies.Add(new Company { Id = 1, PayWeekStart = day });
            db.SaveChanges();
        }
        AppDbContext.LogActivity(AppDbContext.CurrentUserName, $"Pay week changed to {WeekText(day)}");
        return true;
    }

    /// <summary>"Sunday through Saturday" for a week that starts on Sunday.</summary>
    public static string WeekText(DayOfWeek start) => $"{start} through {(DayOfWeek)(((int)start + 6) % 7)}";

    /// <summary>First day of the pay week a date is in.</summary>
    public static DateTime WeekOf(DateTime day, DayOfWeek weekStart) => day.Date.AddDays(-(((int)day.DayOfWeek - (int)weekStart + 7) % 7));

    /// <summary>One employee's hours for the period. <paramref name="entries"/> must go back to
    /// <see cref="WeekOf"/> the period's first day; entries outside that range are ignored.</summary>
    public static (decimal Regular, decimal Overtime) Split(IEnumerable<TimeClockEntry> entries, DateTime periodStart, DateTime periodEnd, DayOfWeek weekStart)
    {
        decimal regular = 0, overtime = 0;
        var from = WeekOf(periodStart, weekStart);
        foreach (var week in entries.Where(t => !t.IsOpen && t.ClockIn.Date >= from && t.ClockIn.Date <= periodEnd.Date).GroupBy(t => WeekOf(t.ClockIn, weekStart)))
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
