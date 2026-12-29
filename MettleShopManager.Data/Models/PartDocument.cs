using System;

namespace MettleShopManager.Models;

/// <summary>A file kept with a part or house part: drawing, spec, work instruction, inspection report...</summary>
public class PartDocument
{
    public int Id { get; set; }
    public int? PartId { get; set; }
    public Part? Part { get; set; }
    public int? HousePartId { get; set; }
    public HousePart? HousePart { get; set; }
    public string Kind { get; set; } = "Drawing";
    public string Revision { get; set; } = "";
    public string FileName { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public DateTime AddedAt { get; set; } = DateTime.Now;
    public string AddedBy { get; set; } = "";

    public static readonly string[] Kinds =
        { "Drawing", "Specification", "Work instruction", "Setup sheet", "Inspection report", "Photo", "Certificate", "Other" };
}
