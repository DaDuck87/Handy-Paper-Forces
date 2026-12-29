using System;

namespace MettleShopManager.Models;

// "Who did what, when" -- written automatically by AppDbContext.SaveChanges.
public class ActivityLogEntry
{
    public int Id { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
    public string User { get; set; } = "";
    public string Text { get; set; } = "";
}
