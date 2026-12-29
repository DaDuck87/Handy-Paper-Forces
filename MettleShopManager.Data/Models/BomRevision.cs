using System;

namespace MettleShopManager.Models;

/// <summary>A released revision of a house part's bill of materials (old app: BOM "Release new revision" / revision history).</summary>
public class BomRevision
{
    public int Id { get; set; }
    public int HousePartId { get; set; }
    public HousePart? HousePart { get; set; }
    public string Rev { get; set; } = "A";
    public DateTime Date { get; set; } = DateTime.Today;
    /// <summary>The BOM lines as they were: JSON list of {PartId, HousePartId, Qty, ScrapPct, Reference, Note}.</summary>
    public string LinesJson { get; set; } = "[]";
}
