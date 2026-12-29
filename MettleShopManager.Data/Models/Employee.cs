using System;
namespace MettleShopManager.Models;

// A lightweight payroll record -- NOT a user account/login. Full employee/user management
// with authentication is a separate, not-yet-built checklist item; this is just enough to
// name whose hours, mileage, and pay a time clock entry / payroll run line belongs to.
public class Employee : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal HourlyRate { get; set; }
    public decimal MileageRatePerMile { get; set; } = 0.67m; // IRS standard rate as of 2026, editable
    public bool Active { get; set; } = true;
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Notes { get; set; } = "";

    public string Position { get; set; } = "";
    /// <summary>Who this person reports to (another employee).</summary>
    public int? SupervisorId { get; set; }
    public Employee? Supervisor { get; set; }
    public DateTime? HireDate { get; set; }
    public string PayType { get; set; } = "Hourly";      // Hourly, Salary
    public decimal SalaryPerPeriod { get; set; }         // used when PayType = Salary
    public decimal CostRate { get; set; }                // labor cost rate for job costing (0 = use pay rate)
    public string Address { get; set; } = "";
    public string EmergencyContactName { get; set; } = "";
    public string EmergencyContactPhone { get; set; } = "";

    public override string ToString() => Name;
}
