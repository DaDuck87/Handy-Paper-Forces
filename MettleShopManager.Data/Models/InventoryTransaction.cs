using System;

namespace MettleShopManager.Models;

public class InventoryTransaction
{
    public int Id { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    public int? PartId { get; set; }
    public Part? Part { get; set; }

    public int? HousePartId { get; set; }
    public HousePart? HousePart { get; set; }

    public string Type { get; set; } = "Adjustment"; // Receipt, Issue, Return, Adjustment, Transfer (older: Receive, Use, Adjust, Build)
    public static readonly string[] Types = { "Receipt", "Issue", "Return", "Adjustment", "Transfer" };
    public string Location { get; set; } = "MAIN";
    public decimal UnitCost { get; set; }
    public int? PurchaseOrderId { get; set; }
    public string User { get; set; } = "";
    public decimal QuantityChange { get; set; } // positive = stock in, negative = stock out

    public string Reference { get; set; } = "";
    public string Notes { get; set; } = "";
}
