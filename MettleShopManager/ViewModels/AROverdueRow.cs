using System;

namespace MettleShopManager.ViewModels;

public class AROverdueRow
{
    public int DocumentId { get; set; }
    public int Number { get; set; }
    public string CustomerName { get; set; } = "";
    public string CustomerEmail { get; set; } = "";
    public DateTime? Due { get; set; }
    public decimal Balance { get; set; }
    public int DaysOverdue { get; set; }
    public string Bucket { get; set; } = "";
}
