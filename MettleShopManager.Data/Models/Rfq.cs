using System;
using System.Collections.Generic;
using System.Linq;

namespace MettleShopManager.Models;

// Request for Quotation: ask vendors to price a scope, compare quotes, award, make a PO.
public class Rfq : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    /// <summary>Number as the old program showed it.</summary>
    public string NumberLabel => MettleShopManager.Data.DocNumbers.Label("RFQ", Number);

    public int Id { get; set; }
    public int Number { get; set; }
    public string Subject { get; set; } = "";
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    public string Scope { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public DateTime? Due { get; set; }
    public string Status { get; set; } = "Draft"; // Draft, Sent, Quotes in, Awarded, Closed
    public int? PurchaseOrderNumber { get; set; }
    public List<RfqItem> Items { get; set; } = new();
    public List<RfqVendor> Vendors { get; set; } = new();

    public int QuotedCount => Vendors.Count(v => v.Quote > 0);
    public decimal? LowestQuote => Vendors.Where(v => v.Quote > 0).Select(v => (decimal?)v.Quote).Min();
}

public class RfqItem
{
    public int Id { get; set; }
    public int RfqId { get; set; }
    public Rfq? Rfq { get; set; }
    public string Description { get; set; } = "";
    public decimal Qty { get; set; } = 1;
    public string Unit { get; set; } = "ea";
}

public class RfqVendor
{
    public int Id { get; set; }
    public int RfqId { get; set; }
    public Rfq? Rfq { get; set; }
    public int? VendorId { get; set; }          // optional link to a saved vendor
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Status { get; set; } = "Invited"; // Invited, Quoted, Declined
    public decimal Quote { get; set; }
    public string Notes { get; set; } = "";
    public bool Awarded { get; set; }
}
