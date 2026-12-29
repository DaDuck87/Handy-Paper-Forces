using System;
using System.Collections.Generic;
using System.Linq;

namespace MettleShopManager.Models;

/// <summary>Extra (or dropped) work on a project, with a price and the customer's answer. Once approved, its
/// price is part of the contract and gets billed with it. Prices are before sales tax, like the contract value.</summary>
public class ChangeOrder : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public DateTime? ChangedAt { get; set; }

    public int Id { get; set; }
    /// <summary>Counts 1, 2, 3... on each project.</summary>
    public int Number { get; set; }
    public string NumberLabel => MettleShopManager.Data.DocNumbers.Label("CO", Number);

    public int ProjectId { get; set; }
    public Project? Project { get; set; }

    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    /// <summary>Extra days the change adds to the job (printed; the schedule isn't moved).</summary>
    public int ExtraDays { get; set; }
    /// <summary>Added to unit cost to work out unit price.</summary>
    public decimal MarkupPct { get; set; }

    public string Status { get; set; } = Draft;
    public const string Draft = "Draft", Sent = "Sent", Approved = "Approved", Declined = "Declined";
    public static readonly string[] Statuses = { Draft, Sent, Approved, Declined };
    public bool IsApproved => Status == Approved;
    public bool IsPending => Status is Draft or Sent;

    // The customer's answer, recorded by the shop.
    public string ApprovedBy { get; set; } = "";
    public DateTime? ApprovedAt { get; set; }
    public string ApprovalMethod { get; set; } = "";
    public string ApprovalReference { get; set; } = "";
    public string RecordedBy { get; set; } = "";
    public static readonly string[] ApprovalMethods = { "Signed copy", "Signed here", "Email", "Purchase order", "In person", "Phone" };
    public byte[]? SignatureImage { get; set; }

    public List<ChangeOrderItem> Items { get; set; } = new();

    public decimal Price => Math.Round(Items.Sum(i => i.Amount), 2, MidpointRounding.AwayFromZero);
    public decimal Cost => Items.Sum(i => i.Cost);
}

public class ChangeOrderItem
{
    public int Id { get; set; }
    public int ChangeOrderId { get; set; }
    public ChangeOrder? ChangeOrder { get; set; }
    public int SortOrder { get; set; }
    /// <summary>Same categories as the project's estimate sheet.</summary>
    public string Category { get; set; } = "Materials";
    public string Description { get; set; } = "";
    public decimal Qty { get; set; } = 1;
    public string Unit { get; set; } = "ea";
    /// <summary>What it costs the shop (not printed).</summary>
    public decimal UnitCost { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Amount => Qty * UnitPrice;
    public decimal Cost => Qty * UnitCost;
}

/// <summary>One stage of a project's original contract (deposit, fabrication, installation...), billed a bit at a time.</summary>
public class ProjectBillingLine
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int SortOrder { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
}
