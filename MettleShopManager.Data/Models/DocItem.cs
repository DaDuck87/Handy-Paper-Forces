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

    public decimal Amount => Qty * Rate;
}
