using System;
using System.Collections.Generic;
using System.Linq;

namespace MettleShopManager.Models;

public class PayrollRun : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    public int Id { get; set; }
    public DateTime PeriodStart { get; set; } = DateTime.Today.AddDays(-13);
    public DateTime PeriodEnd { get; set; } = DateTime.Today;
    public DateTime RunDate { get; set; } = DateTime.Today;
    public string Status { get; set; } = "Draft"; // Draft, Finalized
    public string Notes { get; set; } = "";

    public List<PayrollRunItem> Items { get; set; } = new();

    public decimal TotalGrossPay => Items.Sum(i => i.GrossPay);
    public decimal TotalWithheld => Items.Sum(i => i.Withheld);
    public decimal TotalNetPay => Items.Sum(i => i.NetPay);
}
