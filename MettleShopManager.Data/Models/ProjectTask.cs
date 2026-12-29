using System.Linq;
using System;

namespace MettleShopManager.Models;

public class ProjectTask
{
    public int Id { get; set; }

    public int ProjectId { get; set; }
    public Project? Project { get; set; }

    public string Name { get; set; } = "";

    // StartDate is directly editable when DependsOnTaskId is null (a "root" task).
    // When DependsOnTaskId is set, StartDate is recomputed by the cascading
    // schedule logic (ScheduleCascadeService) as the predecessor's EndDate + 1 day.
    public DateTime StartDate { get; set; } = DateTime.Today;
    public int DurationDays { get; set; } = 1;
    /// <summary>Length in shop hours for tasks measured in hours/minutes (0 = whole-day task). For these
    /// StartDate carries the start time, and DurationDays is the number of working days the task touches.</summary>
    public decimal DurationHours { get; set; }
    /// <summary>Row order on the Gantt (0 = by start date).</summary>
    public int SortOrder { get; set; }

    public bool IsHourly => DurationHours > 0;
    public DateTime StartMoment => Span(StartDate, DurationDays, DurationHours, Parts).start;
    public DateTime EndMoment => Span(StartDate, DurationDays, DurationHours, Parts).end;

    /// <summary>A task split over several days: its parts, "yyyy-MM-ddTHH:mm=hours;..." (empty = one block).</summary>
    public string Parts { get; set; } = "";

    /// <summary>Keep this task's date: the shop planner works around it instead of moving it
    /// (truck loading, travel, install, or any task the user pinned).</summary>
    public bool LockedDate { get; set; }
    /// <summary>When a finished task actually finished (entered when it's marked done); the tasks after it start from here.</summary>
    public DateTime? ActualFinish { get; set; }

    // ---- Made from a part's step (components on the project) ----
    /// <summary>The project part line this task was made for (removing the part removes its tasks).</summary>
    public int? ProjectComponentId { get; set; }
    public ProjectComponent? ProjectComponent { get; set; }
    /// <summary>The library part and step it was made from, and how many pieces: its hours are worked out
    /// again from the part's current step times whenever the project opens (until the task is finished).</summary>
    public int? SourceComponentId { get; set; }
    public string SourceStep { get; set; } = "";
    public decimal SourcePieces { get; set; }

    /// <summary>The parts of a split task, in order (start moment, shop hours).</summary>
    public static System.Collections.Generic.List<(DateTime Start, decimal Hours)> ParseParts(string? parts)
    {
        var list = new System.Collections.Generic.List<(DateTime, decimal)>();
        foreach (var bit in (parts ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = bit.Split('=');
            if (kv.Length == 2 && DateTime.TryParseExact(kv[0].Trim(), "yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var s)
                && decimal.TryParse(kv[1].Trim(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var h) && h > 0)
                list.Add((s, h));
        }
        list.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        return list;
    }

    public static string FormatParts(System.Collections.Generic.IEnumerable<(DateTime Start, decimal Hours)> parts)
        => string.Join(";", parts.OrderBy(p => p.Start).Select(p => $"{p.Start:yyyy-MM-ddTHH:mm}={p.Hours.ToString(System.Globalization.CultureInfo.InvariantCulture)}"));

    /// <summary>Start and finish, following the parts when the task is split.</summary>
    public static (DateTime start, DateTime end) Span(DateTime start, int days, decimal hours, string? parts)
    {
        var ps = ParseParts(parts);
        if (ps.Count == 0) return Moments(start, days, hours);
        return (ShopCalendar.NextWorkMoment(ps[0].Start), ps.Max(p => ShopCalendar.AddWorkHours(ShopCalendar.NextWorkMoment(p.Start), p.Hours)));
    }

    /// <summary>Moves every part of a split task by the same number of working days (times of day kept).</summary>
    public static string ShiftParts(string? parts, DateTime fromDay, DateTime toDay)
    {
        var ps = ParseParts(parts);
        if (ps.Count == 0) return parts ?? "";
        int n = WorkDaysBetween(fromDay.Date, toDay.Date);
        if (n == 0) return FormatParts(ps);
        return FormatParts(ps.Select(p => (ShopCalendar.AddWorkDays(p.Start.Date, n) + p.Start.TimeOfDay, p.Hours)));
    }

    /// <summary>Signed number of working days from one day to another.</summary>
    public static int WorkDaysBetween(DateTime a, DateTime b)
    {
        a = a.Date; b = b.Date;
        if (a == b) return 0;
        int sign = b > a ? 1 : -1, n = 0;
        for (var d = a; d != b && Math.Abs(n) < 5000;)
        {
            d = d.AddDays(sign);
            if (ShopCalendar.IsWorkDay(d)) n += sign;
        }
        return n;
    }

    /// <summary>Splits a task's hours evenly over a number of working days from its start (whole shop
    /// days first; each part starts at opening time except the first, which keeps its start time).</summary>
    public static string SplitEvenly(DateTime start, decimal totalHours, int days)
    {
        days = Math.Max(2, days);
        var each = Math.Round(totalHours / days * 2, MidpointRounding.AwayFromZero) / 2;   // half-hour steps
        var list = new System.Collections.Generic.List<(DateTime, decimal)>();
        var day = ShopCalendar.NextWorkMoment(start);
        decimal left = totalHours;
        for (int i = 0; i < days && left > 0; i++)
        {
            var h = i == days - 1 ? left : Math.Min(each, left);
            list.Add((day, h));
            left -= h;
            var next = ShopCalendar.NextWorkDay(day.Date.AddDays(1));
            day = next + ShopCalendar.OpenOn(next);
        }
        return FormatParts(list);
    }

    /// <summary>Start/end as date-and-time: hour tasks run shop hours from their start time; day tasks
    /// run from opening on the first day to closing on the last.</summary>
    public static (DateTime start, DateTime end) Moments(DateTime start, int days, decimal hours)
    {
        if (hours > 0)
        {
            var s = ShopCalendar.NextWorkMoment(start);
            return (s, ShopCalendar.AddWorkHours(s, hours));
        }
        var d0 = ShopCalendar.NextWorkDay(start.Date);
        var last = ShopCalendar.EndDate(d0, days).Date;
        return (d0 + ShopCalendar.OpenOn(d0), last + ShopCalendar.CloseOn(last));
    }

    /// <summary>Working days an hour task touches.</summary>
    public static int DaysFor(DateTime start, decimal hours)
    {
        var (s, e) = Moments(start, 1, hours);
        return ShopCalendar.WorkDaysSpanned(s, e.TimeOfDay == ShopCalendar.OpenOn(e) && e.Date > s.Date ? e.AddDays(-1) : e);
    }
    /// <summary>Phase bar color (#RRGGBB) -- old app's phase color picker. Empty = default.</summary>
    public string Color { get; set; } = "";

    // Set when the task was created by adding an assembly to the project.
    public int? ProjectAssemblyId { get; set; }
    public ProjectAssembly? ProjectAssembly { get; set; }

    // Phase grouping, milestones and tracking (old app's TasksTab)
    public bool IsPhase { get; set; }
    public bool IsMilestone { get; set; }
    public int? ParentTaskId { get; set; }          // the phase this task belongs to
    public int PercentComplete { get; set; }
    public string Owner { get; set; } = "";
    public string Status { get; set; } = "Not started";
    public string Notes { get; set; } = "";
    public decimal EstimatedHours { get; set; }
    public DateTime? BaselineStart { get; set; }
    public DateTime? BaselineEnd { get; set; }
    public bool? CriticalOverride { get; set; }     // null = calculated
    public static readonly string[] Statuses = { "Not started", "In progress", "Blocked", "Done" };

    /// <summary>
    /// All of this task's dependencies, as "taskId:TYPE:lag" separated by commas, e.g. "12:FS:0,15:SS:2".
    /// TYPE is FS (start after it finishes), SS (start when it starts), FF (finish when it finishes)
    /// or SF (finish when it starts); lag is in working days (can be negative). DependsOnTaskId holds
    /// the first one too (older data has only that, meaning finish-to-start with no lag).
    /// </summary>
    public string DependencySpec { get; set; } = "";
    public static readonly string[] DependencyTypes = { "FS", "SS", "FF", "SF" };

    public System.Collections.Generic.List<TaskDependency> Dependencies()
    {
        var list = new System.Collections.Generic.List<TaskDependency>();
        foreach (var part in DependencySpec.Split(',', System.StringSplitOptions.RemoveEmptyEntries))
        {
            var bits = part.Split(':');
            if (!int.TryParse(bits[0].Trim(), out var id) || id <= 0 || list.Any(x => x.TaskId == id)) continue;
            var type = bits.Length > 1 && DependencyTypes.Contains(bits[1].Trim().ToUpperInvariant()) ? bits[1].Trim().ToUpperInvariant() : "FS";
            var lag = bits.Length > 2 && int.TryParse(bits[2].Trim(), out var l) ? l : 0;
            list.Add(new TaskDependency(id, type, lag));
        }
        if (list.Count == 0 && DependsOnTaskId is int d) list.Add(new TaskDependency(d, "FS", 0));
        return list;
    }
    public System.Collections.Generic.IEnumerable<int> AllPredecessors() => Dependencies().Select(x => x.TaskId);

    public static string BuildSpec(System.Collections.Generic.IEnumerable<TaskDependency> deps)
        => string.Join(",", deps.Select(x => $"{x.TaskId}:{x.Type}:{x.LagDays}"));

    /// <summary>Earliest start this task may have, given one predecessor (lag in working days).
    /// Works for day tasks and hour tasks on either side. Returns a date (day task) or date+time (hour task).</summary>
    public static DateTime Bound(DateTime predStartAt, DateTime predEndAt, string type, int lag, int days, decimal hours)
    {
        DateTime Shift(DateTime t) => lag == 0 ? t : ShopCalendar.AddWorkDays(t.Date, lag) + t.TimeOfDay;
        DateTime m = type switch
        {
            "SS" => ShopCalendar.NextWorkMoment(Shift(predStartAt)),
            "FF" => hours > 0 ? ShopCalendar.SubtractWorkHours(Shift(predEndAt), hours) : OpenAt(ShopCalendar.StartForEnd(Shift(predEndAt).Date, days)),
            "SF" => hours > 0 ? ShopCalendar.SubtractWorkHours(Shift(predStartAt), hours) : OpenAt(ShopCalendar.StartForEnd(Shift(predStartAt).Date, days)),
            _ => ShopCalendar.NextWorkMoment(Shift(predEndAt)),
        };
        if (hours > 0) return m;
        // A whole-day task can't start partway through a day the predecessor is still using.
        var d = type is "FS" or "" && m.TimeOfDay > ShopCalendar.OpenOn(m) ? m.Date.AddDays(1) : m.Date;
        return ShopCalendar.NextWorkDay(d);
    }

    /// <summary>True when a task starting at <paramref name="start"/> begins before <paramref name="allowed"/>
    /// (from <see cref="Allowed"/>). Whole-day tasks compare days; hour tasks compare times.</summary>
    public static bool StartsTooEarly(DateTime start, int days, decimal hours, DateTime allowed)
        => hours > 0 ? Moments(start, days, hours).start < allowed : start.Date < allowed.Date;

    /// <summary>The earliest start a user may CHOOSE for a task given one link. Same as <see cref="Bound"/>,
    /// except a whole-day task linked finish-to-start may be handed off on the day its predecessor
    /// finishes (a short job done that morning -- the old program allowed this). Automatic placement still
    /// uses <see cref="Bound"/> (the next working day).</summary>
    /// An hour task after a whole-day task may likewise start any time on that finish day.
    public static DateTime Allowed(DateTime predStartAt, DateTime predEndAt, string type, int lag, int days, decimal hours, bool predWholeDay = false)
    {
        if (type is "FS" or "" && (hours <= 0 || predWholeDay))
        {
            var day = lag == 0 ? predEndAt.Date : ShopCalendar.AddWorkDays(predEndAt.Date, lag);
            return hours > 0 ? OpenAt(day) : day;
        }
        return Bound(predStartAt, predEndAt, type, lag, days, hours);
    }

    /// <summary>A start moved onto working time: a whole-day task on a day off moves to the next working day;
    /// an hour task outside shop hours moves to the next opening.</summary>
    /// <summary>Opening time on that day.</summary>
    public static DateTime OpenAt(DateTime day) => day.Date + ShopCalendar.OpenOn(day);

    public static DateTime WorkStart(DateTime start, decimal hours)
        => hours > 0 ? ShopCalendar.NextWorkMoment(start) : ShopCalendar.NextWorkDay(start.Date);

    public int? DependsOnTaskId { get; set; }
    public ProjectTask? DependsOnTask { get; set; }

    // Counts only shop working days when shop-hours scheduling is on (see ShopCalendar).
    public DateTime EndDate => ShopCalendar.EndDate(StartDate, DurationDays);
}

public record TaskDependency(int TaskId, string Type, int LagDays);
