using System;

namespace HandyPaperForces.Models;

public class WorkOrder
{
    public int Id { get; set; }
    public int Number { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    public int? ClientId { get; set; }
    public Client? Client { get; set; }

    public int? ProjectId { get; set; }
    public Project? Project { get; set; }

    public string Job { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "Open"; // Open, In Progress, Completed, Cancelled
    public string Notes { get; set; } = "";

    // Calendar: the day the job is scheduled (null = not scheduled yet).
    public DateTime? ScheduledDate { get; set; }
    public string AssignedTo { get; set; } = "";
}
