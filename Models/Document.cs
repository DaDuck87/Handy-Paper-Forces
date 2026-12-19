using System;
using System.Collections.Generic;
using System.Linq;

namespace HandyPaperForces.Models;

public class Document
{
    public int Id { get; set; }
    public DocType Type { get; set; } = DocType.Invoice;
    public int Number { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public DateTime? Due { get; set; }

    public int? ClientId { get; set; }
    public Client? Client { get; set; }

    // Snapshot of the customer at the time the document was created/edited,
    // so a later edit to the Client record doesn't rewrite history on old documents.
    public string CustomerName { get; set; } = "";
    public string CustomerAddress { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public string CustomerEmail { get; set; } = "";

    public string Job { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Status { get; set; } = "Draft"; // Draft, Sent, Paid (Invoice) / Draft, Sent, Accepted (Estimate)

    public List<DocItem> Items { get; set; } = new();

    public decimal Total => Items.Sum(i => i.Amount);
}
