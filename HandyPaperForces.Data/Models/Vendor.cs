namespace HandyPaperForces.Models;

public class Vendor
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Contact { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string Notes { get; set; } = "";

    // ---- 1099 subcontractor reporting ----
    public bool Is1099Subcontractor { get; set; }
    public string TaxId { get; set; } = ""; // SSN or EIN
}
