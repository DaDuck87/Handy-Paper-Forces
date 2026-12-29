using System.Collections.Generic;
using System;

namespace MettleShopManager.Models;

public class WorkOrder : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    /// <summary>Number as the old program showed it.</summary>
    public string NumberLabel => MettleShopManager.Data.DocNumbers.Label("WO", Number);

    public int Id { get; set; }
    public int Number { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    public int? ClientId { get; set; }
    public Client? Client { get; set; }

    public int? ProjectId { get; set; }
    public Project? Project { get; set; }

    public string Job { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "New"; // New, Scheduled, In Progress, On Hold, Completed, Cancelled
    public static readonly string[] Statuses = { "New", "Scheduled", "In Progress", "On Hold", "Completed", "Cancelled" };
    public string Priority { get; set; } = "Normal"; // Low, Normal, High, Urgent
    public decimal EstimatedHours { get; set; }
    public string Materials { get; set; } = "";
    public DateTime? CompletedOn { get; set; }
    public byte[]? SignatureImage { get; set; }
    public DateTime? SignedOn { get; set; }
    public List<WorkOrderTask> Tasks { get; set; } = new();
    public List<WorkOrderPhoto> Photos { get; set; } = new();

    // "Make more": a work order that builds house parts; completing it adds them to stock.
    public int? MakeHousePartId { get; set; }
    public HousePart? MakeHousePart { get; set; }
    public decimal MakeQty { get; set; }
    public bool MakeReceived { get; set; }
    public string Notes { get; set; } = "";

    // Calendar: the day the job is scheduled (null = not scheduled yet).
    public DateTime? ScheduledDate { get; set; }
    public string AssignedTo { get; set; } = "";
    public int? SourceEstimateId { get; set; }
}

public class WorkOrderTask
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }
    public string Text { get; set; } = "";
    public bool Done { get; set; }
    public int SortOrder { get; set; }
}

public class WorkOrderPhoto
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }
    public string Kind { get; set; } = "Before"; // Before, After
    public string RelativePath { get; set; } = ""; // under AppDbContext.FilesFolder
    public string Caption { get; set; } = "";
}
