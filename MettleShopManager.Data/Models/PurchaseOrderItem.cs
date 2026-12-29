namespace MettleShopManager.Models;

public class PurchaseOrderItem
{
    public int Id { get; set; }

    public int PurchaseOrderId { get; set; }
    public PurchaseOrder? PurchaseOrder { get; set; }

    public int? PartId { get; set; }
    public Part? Part { get; set; }

    // Snapshot so the line still reads sensibly even if the Part is later renamed/deleted.
    public string Description { get; set; } = "";
    public string Category { get; set; } = "Materials"; // sheet category, for project committed costs
    public decimal Qty { get; set; } = 1;
    public decimal UnitCost { get; set; }
    public decimal QtyReceived { get; set; }
    public decimal QtyRemaining => System.Math.Max(0, Qty - QtyReceived);

    public decimal Amount => Qty * UnitCost;
}
