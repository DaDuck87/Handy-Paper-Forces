using System;

namespace MettleShopManager.Models;

// Stock held for a project. Open reservations reduce a part's "available" quantity.
public class PartReservation
{
    public int Id { get; set; }
    public int PartId { get; set; }
    public Part? Part { get; set; }
    public decimal Qty { get; set; }
    public int? ProjectId { get; set; }
    public Project? Project { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public string Status { get; set; } = "Open"; // Open, Released
    public string Notes { get; set; } = "";
}
