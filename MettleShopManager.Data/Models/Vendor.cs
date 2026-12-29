namespace MettleShopManager.Models;

public class Vendor : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Code { get; set; } = "";
    public string Terms { get; set; } = "";       // payment terms, e.g. Net 30
    public int LeadDays { get; set; }
    public bool Approved { get; set; } = true;
    public int Quality { get; set; }              // 1-5, 0 = not rated

    // ---- 1099 subcontractor reporting ----
    public bool Is1099Subcontractor { get; set; }
    public string TaxId { get; set; } = ""; // SSN or EIN
}
