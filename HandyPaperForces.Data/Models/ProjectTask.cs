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

    /// <summary>Earliest start this task may have, given one predecessor's dates (working days).</summary>
    public static DateTime Bound(DateTime predStart, DateTime predEnd, string type, int lag, int duration) => type switch
    {
        "SS" => ShopCalendar.NextWorkDay(ShopCalendar.AddWorkDays(predStart, lag)),
        "FF" => ShopCalendar.StartForEnd(ShopCalendar.AddWorkDays(predEnd, lag), duration),
        "SF" => ShopCalendar.StartForEnd(ShopCalendar.AddWorkDays(predStart, lag), duration),
        _ => ShopCalendar.NextWorkDay(ShopCalendar.AddWorkDays(ShopCalendar.NextWorkDay(predEnd.AddDays(1)), lag)),
    };

    public int? DependsOnTaskId { get; set; }
    public ProjectTask? DependsOnTask { get; set; }

    // Counts only shop working days when shop-hours scheduling is on (see ShopCalendar).
    public DateTime EndDate => ShopCalendar.EndDate(StartDate, DurationDays);
}

public record TaskDependency(int TaskId, string Type, int LagDays);
