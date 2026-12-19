namespace HandyPaperForces.Models;

// A purchased / raw-stock inventory item (bought from a vendor), as opposed to a
// HousePart, which is something fabricated/assembled in-house from a BOM.
public class Part
{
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

    public override string ToString() => string.IsNullOrWhiteSpace(PartNumber) ? Name : $"{PartNumber} - {Name}";
}
