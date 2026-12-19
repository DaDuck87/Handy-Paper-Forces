namespace HandyPaperForces.Models;

// A lightweight payroll record -- NOT a user account/login. Full employee/user management
// with authentication is a separate, not-yet-built checklist item; this is just enough to
// name whose hours, mileage, and pay a time clock entry / payroll run line belongs to.
public class Employee
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal HourlyRate { get; set; }
    public decimal MileageRatePerMile { get; set; } = 0.67m; // IRS standard rate as of 2026, editable
    public bool Active { get; set; } = true;
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Notes { get; set; } = "";

    public override string ToString() => Name;
}
