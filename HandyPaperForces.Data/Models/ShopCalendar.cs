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

    public static void Load(Company c)
    {
        Enabled = c.ShopHoursEnabled;
        WorkingDays = ParseDays(c.WorkingDays);
    }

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
}
