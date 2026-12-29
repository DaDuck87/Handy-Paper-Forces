using System.Collections.Generic;

namespace MettleShopManager.Models;

// Something built in-house from a bill of materials (other Parts and/or other HouseParts),
// as opposed to a Part, which is bought as-is from a vendor.
public class HousePart : IVersioned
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
    public string Unit { get; set; } = "ea";

    public decimal QuantityOnHand { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }

    public string Notes { get; set; } = "";

    public string Revision { get; set; } = "A";
    public int LeadDays { get; set; }
    public decimal SafetyStock { get; set; }
    public string Instructions { get; set; } = "";   // work instructions / setup notes
    public bool Active { get; set; } = true;

    public List<BomItem> BomItems { get; set; } = new();

    public override string ToString() => string.IsNullOrWhiteSpace(PartNumber) ? Name : $"{PartNumber} - {Name}";
}
