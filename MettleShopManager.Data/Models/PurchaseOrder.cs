using System;
using System.Collections.Generic;
using System.Linq;

namespace MettleShopManager.Models;

public class PurchaseOrder : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    /// <summary>Number as the old program showed it.</summary>
    public string NumberLabel => MettleShopManager.Data.DocNumbers.Label("PO", Number);

    public int Id { get; set; }
    public int Number { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    public int? VendorId { get; set; }
    public Vendor? Vendor { get; set; }

    public int? ProjectId { get; set; }
    public Project? Project { get; set; }

    public string Status { get; set; } = "Draft";
    public static readonly string[] Statuses = { "Draft", "Sent", "Acknowledged", "Partially Received", "Received", "Closed", "Cancelled" };
    public DateTime? DeliveryDate { get; set; }    // delivery needed by
    public DateTime? ReceivedDate { get; set; }
    public decimal Shipping { get; set; }          // shipping / other charges
    /// <summary>Still expecting goods (counts as "on order" and as a project commitment).</summary>
    public bool IsOpen => Status != "Cancelled" && Status != "Closed" && Status != "Received";
    public string Notes { get; set; } = "";

    public List<PurchaseOrderItem> Items { get; set; } = new();

    public decimal ItemsTotal => Items.Sum(i => i.Amount);
    public decimal Total => ItemsTotal + Shipping;
}
