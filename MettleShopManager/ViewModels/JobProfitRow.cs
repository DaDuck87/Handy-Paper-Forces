namespace MettleShopManager.ViewModels;

public class JobProfitRow
{
    public string ClientName { get; set; } = "";
    public decimal TotalInvoiced { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal Profit => TotalInvoiced - TotalExpenses;
    public decimal MarginPercent => TotalInvoiced == 0 ? 0 : Profit / TotalInvoiced * 100m;
}
