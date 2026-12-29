using System;

namespace MettleShopManager.Models;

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

    /// <summary>Shop opening and closing time (used by tasks measured in hours). Defaults 8:00 - 16:00.</summary>
    public static TimeSpan Open { get; set; } = new(8, 0, 0);
    public static TimeSpan Close { get; set; } = new(16, 0, 0);

    /// <summary>Dates that differ from the normal week: closed (holidays, shutdowns) or open with their
    /// own hours (a short day like 8:00-12:00, or a Saturday worked).</summary>
    public static System.Collections.Generic.Dictionary<DateTime, (bool Closed, TimeSpan Open, TimeSpan Close)> Exceptions { get; set; } = new();

    /// <summary>Loads the shop's date exceptions (call after <see cref="Load"/>).</summary>
    public static void LoadExceptions(System.Collections.Generic.IEnumerable<ShopDayException> rows)
    {
        var map = new System.Collections.Generic.Dictionary<DateTime, (bool, TimeSpan, TimeSpan)>();
        foreach (var r in rows)
        {
            if (r.Closed) { map[r.Date.Date] = (true, Open, Close); continue; }
            var o = TimeSpan.TryParse(r.Open, out var oo) ? oo : Open;
            var c = TimeSpan.TryParse(r.Close, out var cc) ? cc : Close;
            map[r.Date.Date] = c > o ? (false, o, c) : (true, Open, Close);
        }
        Exceptions = map;
    }

    /// <summary>Opening time on a given day (its own hours on a short day).</summary>
    public static TimeSpan OpenOn(DateTime d) => Exceptions.TryGetValue(d.Date, out var x) && !x.Closed ? x.Open : Open;
    /// <summary>Closing time on a given day.</summary>
    public static TimeSpan CloseOn(DateTime d) => Exceptions.TryGetValue(d.Date, out var x) && !x.Closed ? x.Close : Close;
    /// <summary>Shop hours on a given day (0 on a day off).</summary>
    public static decimal HoursOn(DateTime d) => IsWorkDay(d) ? (decimal)(CloseOn(d) - OpenOn(d)).TotalHours : 0;

    public static void Load(Company c)
    {
        // Shop hours and working days always apply to scheduling (the old on/off switch is gone).
        Enabled = true;
        WorkingDays = ParseDays(c.WorkingDays);
        HoursPerDay = 8m;
        Open = new(8, 0, 0);
        Close = new(16, 0, 0);
        if (TimeSpan.TryParse(c.ShopOpen, out var open) && TimeSpan.TryParse(c.ShopClose, out var close) && close > open)
        {
            Open = open;
            Close = close;
            HoursPerDay = (decimal)(close - open).TotalHours;
        }
    }

    /// <summary>The first moment work can happen at or after <paramref name="t"/> (shop open, working day).</summary>
    public static DateTime NextWorkMoment(DateTime t)
    {
        for (int i = 0; i < 400; i++)
        {
            if (IsWorkDay(t.Date) && t.TimeOfDay < CloseOn(t))
                return t.TimeOfDay < OpenOn(t) ? t.Date + OpenOn(t) : t;
            t = t.Date.AddDays(1);
        }
        return t;
    }

    /// <summary>When a job of <paramref name="hours"/> shop hours that starts at <paramref name="start"/> finishes
    /// (it carries over to the next working day at closing time).</summary>
    public static DateTime AddWorkHours(DateTime start, decimal hours)
    {
        var t = NextWorkMoment(start);
        var left = (double)Math.Max(0, hours);
        for (int i = 0; i < 2000 && left > 1e-9; i++)
        {
            var avail = (CloseOn(t) - t.TimeOfDay).TotalHours;
            if (left <= avail + 1e-9) return t.AddHours(left);
            left -= avail;
            t = NextWorkMoment(t.Date.AddDays(1));
        }
        return t;
    }

    /// <summary>The start that makes a job of <paramref name="hours"/> shop hours finish at <paramref name="end"/>.</summary>
    public static DateTime SubtractWorkHours(DateTime end, decimal hours)
    {
        var t = end;
        // Step back to a working moment.
        for (int i = 0; i < 400 && (!IsWorkDay(t.Date) || t.TimeOfDay <= OpenOn(t)); i++)
            t = t.Date.AddDays(-1) + CloseOn(t.Date.AddDays(-1));
        if (t.TimeOfDay > CloseOn(t)) t = t.Date + CloseOn(t);
        var left = (double)Math.Max(0, hours);
        for (int i = 0; i < 2000 && left > 1e-9; i++)
        {
            var avail = (t.TimeOfDay - OpenOn(t)).TotalHours;
            if (left <= avail + 1e-9) return t.AddHours(-left);
            left -= avail;
            var d = t.Date.AddDays(-1);
            for (int g = 0; g < 400 && !IsWorkDay(d); g++) d = d.AddDays(-1);
            t = d + CloseOn(d);
        }
        return t;
    }

    /// <summary>Working days touched from one date to another, both included (at least 1).</summary>
    public static int WorkDaysSpanned(DateTime from, DateTime to)
    {
        int n = 0;
        for (var d = from.Date; d <= to.Date && n < 5000; d = d.AddDays(1)) if (IsWorkDay(d)) n++;
        return Math.Max(1, n);
    }

    /// <summary>Reads a task length: "3" or "3d" = days, "4h" / "4.5h" = hours, "90m" = minutes.
    /// Returns (days, hours) where hours &gt; 0 means an hour-based task.</summary>
    public static bool TryParseLength(string? text, out int days, out decimal hours)
    {
        days = 1; hours = 0;
        var s = (text ?? "").Trim().ToLowerInvariant().Replace(" ", "");
        if (s.Length == 0) return false;
        decimal v;
        if (s.EndsWith("m") || s.EndsWith("min"))
        {
            if (!decimal.TryParse(s.TrimEnd('n', 'i', 'm'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out v) || v <= 0) return false;
            hours = v / 60m; return true;
        }
        if (s.EndsWith("h") || s.EndsWith("hr") || s.EndsWith("hrs"))
        {
            if (!decimal.TryParse(s.TrimEnd('s', 'r', 'h'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out v) || v <= 0) return false;
            hours = v; return true;
        }
        if (!decimal.TryParse(s.TrimEnd('s', 'y', 'a', 'd'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out v) || v <= 0) return false;
        if (v != Math.Floor(v)) { hours = v * HoursPerDay; return true; }   // e.g. 1.5 days
        days = (int)v; return true;
    }

    public static string FormatLength(int days, decimal hours)
    {
        if (hours <= 0) return days + "d";
        if (hours < 1) return Math.Round(hours * 60) + "m";
        return hours.ToString("0.##") + "h";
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

    public static bool IsWorkDay(DateTime d)
    {
        if (!Enabled) return true;
        if (Exceptions.TryGetValue(d.Date, out var x)) return !x.Closed;
        return WorkingDays[(int)d.DayOfWeek];
    }

    public static DateTime NextWorkDay(DateTime d)
    {
        var x = d.Date;
        for (int i = 0; i < 400 && !IsWorkDay(x); i++) x = x.AddDays(1);
        return x;
    }

    /// <summary>Last day of a task that starts on <paramref name="start"/> and takes
    /// <paramref name="durationDays"/> working days.</summary>
    public static DateTime EndDate(DateTime start, int durationDays)
    {
        int n = Math.Max(1, durationDays);
        if (!Enabled) return start.Date.AddDays(n - 1);
        // A task placed on a day off on purpose (travel on a weekend) counts that day as its first.
        var d = start.Date;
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
        for (int i = 0; i < 400 && Enabled && !IsWorkDay(e); i++) e = e.AddDays(-1);
        return AddWorkDays(e, -(Math.Max(1, durationDays) - 1));
    }
}
