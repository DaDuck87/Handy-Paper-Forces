using System;

namespace MettleShopManager.Models;

public class Expense : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    public int Id { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    // Optional link to a Vendor record (needed for 1099 reporting); VendorName is a free-text
    // fallback/snapshot for expenses paid to someone who isn't a tracked Vendor (gas, supplies, etc.).
    public int? VendorId { get; set; }
    public Vendor? Vendor { get; set; }
    public string VendorName { get; set; } = "";

    public string Category { get; set; } = "Materials"; // Materials, Supplies, Fuel, Tools, Subcontractor, Office, Other
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "Card"; // Cash, Check, Card, Bank Transfer, Other

    // ---- Receipt photo capture ----
    // Path is relative to AppDbContext.FilesFolder (same storage convention as Attachment).
    public string ReceiptFilePath { get; set; } = "";

    // ---- Billable-to-client sync ----
    public bool Billable { get; set; }
    public int? ClientId { get; set; }
    public Client? Client { get; set; }
    public bool IsBilled { get; set; }
    public int? DocumentId { get; set; } // the Invoice this expense was added to, once billed
    public Document? Document { get; set; }

    public string Notes { get; set; } = "";

    public string Reference { get; set; } = "";
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    public int? PurchaseOrderId { get; set; }      // payment made against a PO
    public bool Markup { get; set; } = true;       // bill the customer cost + 20%
    public decimal BilledPrice { get; set; }       // what the invoice line was billed at
    public bool AttachReceiptToInvoice { get; set; }

    public const decimal MarkupRate = 0.20m;
    public decimal PriceToBill => Math.Round(Amount * (Markup ? 1 + MarkupRate : 1m), 2, System.MidpointRounding.AwayFromZero);
}
