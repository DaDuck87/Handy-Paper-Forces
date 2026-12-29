using System;
using System.Collections.Generic;

namespace MettleShopManager.Models;

public class Project : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    /// <summary>Number as the old program showed it.</summary>
    public string NumberLabel => MettleShopManager.Data.DocNumbers.Label("PRJ", Number);

    public int Id { get; set; }
    public int Number { get; set; }
    public string Name { get; set; } = "";

    public int? ClientId { get; set; }
    public Client? Client { get; set; }

    public string Location { get; set; } = "";
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime? EndDate { get; set; }           // target finish
    public string Status { get; set; } = "Planning"; // Bidding, Planning, Active, On Hold, Completed, Cancelled
    /// <summary>People on this project. The first is the shop's shared worker (projects queue for them in
    /// start-date order); each extra one works only this project, so its tasks can run side by side.</summary>
    public int Workers { get; set; } = 1;
    public static readonly string[] Statuses = { "Bidding", "Planning", "Active", "On Hold", "Completed", "Cancelled" };
    public string Notes { get; set; } = "";
    /// <summary>The original contract, before sales tax. Approved change orders are added on top (see ProjectBilling).</summary>
    public decimal ContractValue { get; set; }
    public List<ChangeOrder> ChangeOrders { get; set; } = new();
    /// <summary>Stages the original contract is billed in.</summary>
    public List<ProjectBillingLine> BillingLines { get; set; } = new();
    /// <summary>Held back from each stage bill until the end, in percent.</summary>
    public decimal RetainagePct { get; set; }

    // Estimate sheet (old app's SheetTab)
    public decimal SheetContingency { get; set; } = 5m;
    public decimal SheetMarkup { get; set; } = 20m;
    public List<ProjectSheetLine> SheetLines { get; set; } = new();

    public List<ProjectTask> Tasks { get; set; } = new();
    public List<ProjectAttachment> Attachments { get; set; } = new();
    public List<ProjectAssembly> Assemblies { get; set; } = new();
    public List<ProjectComponent> Components { get; set; } = new();
    public List<ProjectHardware> Hardware { get; set; } = new();
}

public class ProjectSheetLine
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int SortOrder { get; set; }
    public string Category { get; set; } = "Materials";
    public string Description { get; set; } = "";
    public decimal Qty { get; set; } = 1;
    public string Unit { get; set; } = "ea";
    public decimal UnitCost { get; set; }
    public decimal Amount => Qty * UnitCost;

    public static readonly string[] Categories = { "Labor", "Materials", "Subcontractors", "Equipment", "Permits", "Other" };

    /// <summary>Maps an expense or PO category onto a sheet category (old app's sheetCat).</summary>
    public static string SheetCategory(string? c) => (c ?? "").Trim() switch
    {
        "Labor" => "Labor",
        "Materials" or "Material" or "Supplies" => "Materials",
        "Subcontractor" or "Subcontractors" => "Subcontractors",
        "Tools" or "Tools & Equipment" or "Equipment" => "Equipment",
        "Permits" or "Permit" => "Permits",
        _ => "Other",
    };
}
