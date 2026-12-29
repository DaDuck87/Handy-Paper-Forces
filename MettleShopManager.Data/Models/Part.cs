namespace MettleShopManager.Models;

// A purchased / raw-stock inventory item (bought from a vendor), as opposed to a
// HousePart, which is something fabricated/assembled in-house from a BOM.
public class Part : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    public int Id { get; set; }
    public string PartNumber { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Unit { get; set; } = "ea"; // ea, ft, lb, sheet, etc.
    public string Category { get; set; } = "";

    public decimal QuantityOnHand { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }
    public decimal UnitCost { get; set; }

    public int? VendorId { get; set; }
    public Vendor? Vendor { get; set; }

    public string Notes { get; set; } = "";

    public string Revision { get; set; } = "A";
    public string PartType { get; set; } = "Buy";   // Buy, Outsource (things made in-house are House Parts)
    public decimal SafetyStock { get; set; }
    public int LeadDays { get; set; }
    public bool Active { get; set; } = true;
    public bool LotTracked { get; set; }
    public static readonly string[] Types = { "Buy", "Outsource" };

    public override string ToString() => string.IsNullOrWhiteSpace(PartNumber) ? Name : $"{PartNumber} - {Name}";
}
