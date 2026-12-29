using System;

namespace MettleShopManager.Models;

// A deleted record kept for 30 days so it can be restored. Json holds the full record
// (including its line items / tasks / payments) as it was at the moment of deletion.
public class TrashItem
{
    public int Id { get; set; }
    public string Kind { get; set; } = "";      // CLR type name, e.g. "Document"
    public string KindLabel { get; set; } = ""; // friendly, e.g. "Invoice"
    public string Label { get; set; } = "";
    public string Json { get; set; } = "";
    public DateTime DeletedAt { get; set; } = DateTime.Now;
    public string DeletedBy { get; set; } = "";
}
