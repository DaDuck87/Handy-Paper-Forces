using System;

namespace MettleShopManager.Models;

public class Attachment
{
    public int Id { get; set; }

    public int DocumentId { get; set; }
    public Document? Document { get; set; }

    public string FileName { get; set; } = "";
    // Path is relative to AppDbContext.DataFolder/files/
    public string RelativePath { get; set; } = "";
    public DateTime AddedAt { get; set; } = DateTime.Now;
}
