namespace MettleShopManager.Models;

public class TimeEstimateItem
{
    public int Id { get; set; }

    public int TimeEstimateId { get; set; }
    public TimeEstimate? TimeEstimate { get; set; }

    public int? ComponentId { get; set; }
    public FabricationComponent? Component { get; set; }

    // Snapshot from the library component at the time it was added, so editing or
    // deleting a library component later doesn't rewrite the history of past estimates.
    public string Name { get; set; } = "";
    public string Group { get; set; } = "";
    public string Style { get; set; } = "";
    public decimal MinutesPerUnit { get; set; }

    public decimal Quantity { get; set; } = 1;
    public int SortOrder { get; set; }

    public decimal TotalMinutes => MinutesPerUnit * Quantity;
}
