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

    public int? DependsOnTaskId { get; set; }
    public ProjectTask? DependsOnTask { get; set; }

    // Counts only shop working days when shop-hours scheduling is on (see ShopCalendar).
    public DateTime EndDate => ShopCalendar.EndDate(StartDate, DurationDays);
}
