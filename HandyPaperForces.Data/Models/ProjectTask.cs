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

    public int? DependsOnTaskId { get; set; }
    public ProjectTask? DependsOnTask { get; set; }

    // Counts only shop working days when shop-hours scheduling is on (see ShopCalendar).
    public DateTime EndDate => ShopCalendar.EndDate(StartDate, DurationDays);
}
