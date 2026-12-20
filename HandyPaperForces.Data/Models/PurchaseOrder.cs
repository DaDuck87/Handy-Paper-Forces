using System;
using System.Collections.Generic;
using System.Linq;

namespace HandyPaperForces.Models;

public class PurchaseOrder
{
    public int Id { get; set; }
    public int Number { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;

    public int? VendorId { get; set; }
    public Vendor? Vendor { get; set; }

    public int? ProjectId { get; set; }
    public Project? Project { get; set; }

    public string Status { get; set; } = "Draft"; // Draft, Sent, Received
    public string Notes { get; set; } = "";

    public List<PurchaseOrderItem> Items { get; set; } = new();

    public decimal Total => Items.Sum(i => i.Amount);
}
