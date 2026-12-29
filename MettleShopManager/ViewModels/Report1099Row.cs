namespace MettleShopManager.ViewModels;

public class Report1099Row
{
    public string VendorName { get; set; } = "";
    public string TaxId { get; set; } = "";
    public decimal TotalPaid { get; set; }
    public bool MeetsThreshold => TotalPaid >= 600m;
}
