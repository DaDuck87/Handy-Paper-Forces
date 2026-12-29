namespace MettleShopManager.Models;

public class DocItem
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public Document? Document { get; set; }

    public string Category { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Qty { get; set; } = 1;
    public decimal Rate { get; set; } = 0;

    // Progress billing: what part of the project's contract this line bills (neither = the rest of the contract).
    public int? BillingLineId { get; set; }
    public int? ChangeOrderId { get; set; }
    /// <summary>Money held back until the end (negative), or billed again later (positive).</summary>
    public bool IsRetainage { get; set; }

    public decimal Amount => Qty * Rate;
}
