using System.Linq;
using System;

namespace HandyPaperForces.Models;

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
    public DateTime StartMoment => Moments(StartDate, DurationDays, DurationHours).start;
    public DateTime EndMoment => Moments(StartDate, DurationDays, DurationHours).end;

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
