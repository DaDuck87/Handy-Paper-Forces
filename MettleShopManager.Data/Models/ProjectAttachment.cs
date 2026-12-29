using System;

namespace MettleShopManager.Models;

public class ProjectAttachment
{
    public int Id { get; set; }

    public int ProjectId { get; set; }
    public Project? Project { get; set; }

    public string FileName { get; set; } = "";
    /// <summary>What it is (Drawings, Field Reports, Site Visit Reports, Hardware Lists...): also its folder.</summary>
    public string Category { get; set; } = "";
    // Path is relative to AppDbContext.FilesFolder.
    public string RelativePath { get; set; } = "";
    public DateTime AddedAt { get; set; } = DateTime.Now;
}
