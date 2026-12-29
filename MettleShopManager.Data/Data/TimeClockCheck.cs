using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Models;

namespace MettleShopManager.Data;

/// <summary>Spots time-clock entries that can't be right: out before in, very long shifts, times in
/// the future, and shifts that overlap another one for the same person (overnight shifts are fine).</summary>
public static class TimeClockCheck
{
    public const double LongShiftHours = 16;

    public static List<string> Problems(AppDbContext db, int employeeId, DateTime clockIn, DateTime? clockOut, decimal? manualHours,
        int excludeId = 0, DateTime? now = null)
    {
        var list = new List<string>();
        var at = now ?? DateTime.Now;
        if (manualHours is decimal mh)
        {
            if (mh > (decimal)LongShiftHours) list.Add($"{mh:0.##} hours in one entry is more than {LongShiftHours:0} hours.");
            return list; // manual hours have no real times to compare
        }
        if (clockOut is DateTime o && o < clockIn) list.Add("Clock-out is before clock-in.");
        if (clockIn > at.AddMinutes(5)) list.Add("Clock-in is in the future.");
        if (clockOut is DateTime o2 && o2 > at.AddMinutes(5)) list.Add("Clock-out is in the future.");
        var end = clockOut ?? at;
        if ((end - clockIn).TotalHours > LongShiftHours) list.Add($"This shift is {(end - clockIn).TotalHours:0.#} hours long.");

        var others = db.TimeClockEntries
            .Where(t => t.EmployeeId == employeeId && t.Id != excludeId && t.ManualHours == null)
            .Where(t => t.ClockIn < end && (t.ClockOut == null || t.ClockOut > clockIn))
            .OrderBy(t => t.ClockIn).Take(3).ToList();
        foreach (var t in others)
            list.Add($"It overlaps another entry: {t.ClockIn:g} to {(t.ClockOut is DateTime x ? x.ToString("g") : "still clocked in")}.");
        return list;
    }
}
