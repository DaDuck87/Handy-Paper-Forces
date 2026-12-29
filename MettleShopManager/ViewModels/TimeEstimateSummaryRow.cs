namespace MettleShopManager.ViewModels;

/// <summary>A read-only subtotal row in the estimate's Results breakdown, grouped by Group + Style.</summary>
public class TimeEstimateSummaryRow
{
    public string Group { get; set; } = "";
    public string Style { get; set; } = "";
    public decimal TotalMinutes { get; set; }
    public decimal TotalHours => TotalMinutes / 60m;
}
