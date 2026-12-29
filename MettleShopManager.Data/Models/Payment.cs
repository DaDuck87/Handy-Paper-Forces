using System;

namespace MettleShopManager.Models;

public class Payment
{
    public int Id { get; set; }

    public int DocumentId { get; set; }
    public Document? Document { get; set; }

    public DateTime Date { get; set; } = DateTime.Today;
    public string Method { get; set; } = "Cash"; // Cash, Check, Card, Bank Transfer, Other
    public string Reference { get; set; } = "";
    public decimal Amount { get; set; }
    public string Notes { get; set; } = "";
}
