using System;

namespace HandyPaperForces.Models;

// Request for Information: a question to the owner/designer/inspector and their answer.
public class Rfi
{
    /// <summary>Number as the old program showed it.</summary>
    public string NumberLabel => HandyPaperForces.Data.DocNumbers.Label("RFI", Number);

    public int Id { get; set; }
    public int Number { get; set; }
    public string Subject { get; set; } = "";
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    public string Question { get; set; } = "";
    public string ToName { get; set; } = "";
    public string ToCompany { get; set; } = "";
    public string ToEmail { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public DateTime? Due { get; set; }
    public string Priority { get; set; } = "Normal"; // Low, Normal, High, Urgent
    public string Status { get; set; } = "Open";     // Open, Answered, Closed
    public string Response { get; set; } = "";
    public DateTime? ResponseDate { get; set; }
    public decimal CostImpact { get; set; }
    public int ScheduleImpactDays { get; set; }

    public bool IsOverdue => Status == "Open" && Due.HasValue && Due.Value.Date < DateTime.Today;
    public string DirectedTo => !string.IsNullOrWhiteSpace(ToName) ? ToName : ToCompany;
}
