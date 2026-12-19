using System;

namespace HandyPaperForces.Models;

public class InventoryTransaction
{
    public int Id { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    public int? PartId { get; set; }
    public Part? Part { get; set; }

    public int? HousePartId { get; set; }
    public HousePart? HousePart { get; set; }

    public string Type { get; set; } = "Adjust"; // Receive, Use, Adjust, Build
    public decimal QuantityChange { get; set; } // positive = stock in, negative = stock out

    public string Reference { get; set; } = "";
    public string Notes { get; set; } = "";
}
