using System;

namespace HandyPaperForces.Models;

/// <summary>
/// App-wide working-day calendar, loaded from Company settings at startup and whenever
/// settings are saved. When disabled, every day counts as a work day (the old behavior).
/// </summary>
public static class ShopCalendar
{
    public static bool Enabled { get; set; }
    public static bool[] WorkingDays { get; set; } = { false, true, true, true, true, true, false }; // Sun..Sat

    /// <summary>Shop hours in one working day (from open/close when shop hours are on, else 8).</summary>
    public static decimal HoursPerDay { get; set; } = 8m;

    public static void Load(Company c)
    {
        Enabled = c.ShopHoursEnabled;
        WorkingDays = ParseDays(c.WorkingDays);
        HoursPerDay = 8m;
        if (c.ShopHoursEnabled && TimeSpan.TryParse(c.ShopOpen, out var open) && TimeSpan.TryParse(c.ShopClose, out var close) && close > open)
            HoursPerDay = (decimal)(close - open).TotalHours;
    }

    /// <summary>Working days needed for a number of shop hours (at least 1).</summary>
    public static int DaysForHours(decimal hours)
        => Math.Max(1, (int)Math.Ceiling(hours / (HoursPerDay <= 0 ? 8m : HoursPerDay)));

    public static bool[] ParseDays(string? mask)
    {
        var days = new bool[7];
        if (string.IsNullOrEmpty(mask) || mask.Length != 7) mask = "0111110";
        for (int i = 0; i < 7; i++) days[i] = mask[i] == '1';
        if (Array.TrueForAll(days, d => !d)) days = new[] { false, true, true, true, true, true, false };
        return days;
    }

    public static bool IsWorkDay(DateTime d) => !Enabled || WorkingDays[(int)d.DayOfWeek];

    public static DateTime NextWorkDay(DateTime d)
    {
        var x = d.Date;
        for (int i = 0; i < 14 && !IsWorkDay(x); i++) x = x.AddDays(1);
        return x;
    }

    /// <summary>Last day of a task that starts on <paramref name="start"/> and takes
    /// <paramref name="durationDays"/> working days.</summary>
    public static DateTime EndDate(DateTime start, int durationDays)
    {
        int n = Math.Max(1, durationDays);
        if (!Enabled) return start.Date.AddDays(n - 1);
        var d = NextWorkDay(start);
        int counted = 1;
        while (counted < n)
        {
            d = d.AddDays(1);
            if (IsWorkDay(d)) counted++;
        }
        return d;
    }

    /// <summary>Moves a date by a number of working days (negative goes back).</summary>
    public static DateTime AddWorkDays(DateTime d, int days)
    {
        d = d.Date;
        int step = days < 0 ? -1 : 1, left = Math.Abs(days), guard = 0;
        while (left > 0 && guard++ < 10000)
        {
            d = d.AddDays(step);
            if (IsWorkDay(d)) left--;
        }
        return d;
    }

    /// <summary>The start date that makes a task of <paramref name="durationDays"/> working days finish on <paramref name="end"/>.</summary>
    public static DateTime StartForEnd(DateTime end, int durationDays)
    {
        var e = end.Date;
        while (Enabled && !IsWorkDay(e)) e = e.AddDays(-1);
        return AddWorkDays(e, -(Math.Max(1, durationDays) - 1));
    }
}
