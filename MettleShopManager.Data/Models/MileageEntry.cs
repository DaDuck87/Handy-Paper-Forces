using System;

namespace MettleShopManager.Models;

public class MileageEntry
{
    public int Id { get; set; }

    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public DateTime Date { get; set; } = DateTime.Today;
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public decimal Miles { get; set; }
    public decimal RatePerMile { get; set; } = 0.67m; // snapshotted at entry time
    public string Purpose { get; set; } = "";
    public string Notes { get; set; } = "";

    public decimal Reimbursement => Miles * RatePerMile;
}
