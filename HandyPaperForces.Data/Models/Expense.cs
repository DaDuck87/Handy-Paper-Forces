using System;

namespace HandyPaperForces.Models;

public class Expense
{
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
}
