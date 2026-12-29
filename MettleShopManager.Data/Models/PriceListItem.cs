namespace MettleShopManager.Models;

// A saved service or material that can be picked onto invoices/estimates ("From price list").
public class PriceListItem
{
    public int Id { get; set; }
    public string Description { get; set; } = "";
    public string Category { get; set; } = "Labor / Service";
    public decimal Rate { get; set; }
    public override string ToString() => $"{Description} ({Rate:C})";
}
