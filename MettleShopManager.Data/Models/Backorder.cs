using System;

namespace MettleShopManager.Models;

/// <summary>
/// The part of an issue (use / ship) that couldn't come out of stock because there wasn't
/// enough on hand. What was on hand went out right away; this row remembers the rest. Open
/// backorders count against "available", so the shortage shows up in Stock and in the reorder
/// suggestions, and the next receipt of the part fills them oldest first.
/// </summary>
public class Backorder
{
    public int Id { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    public int? PartId { get; set; }
    public Part? Part { get; set; }
    public int? HousePartId { get; set; }
    public HousePart? HousePart { get; set; }

    public decimal Qty { get; set; }          // still owed
    public decimal OriginalQty { get; set; }  // owed when the backorder was made
    public string Location { get; set; } = "MAIN";
    public string Reference { get; set; } = "";
    public string Notes { get; set; } = "";
    public string User { get; set; } = "";

    public string Status { get; set; } = "Open"; // Open, Filled, Cancelled
    public DateTime? ClosedDate { get; set; }

    public bool IsOpen => Status == "Open";
}
