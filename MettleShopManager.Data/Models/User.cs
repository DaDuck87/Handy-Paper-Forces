using System;

namespace MettleShopManager.Models;

// A login account. Separate from Employee (a payroll record) -- a User can optionally be
// linked to an Employee record, but doesn't have to be (e.g. an owner/admin account with no
// payroll history).
public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";

    // Format: "{iterations}.{base64 salt}.{base64 hash}" -- see Services/AuthService.
    public string PasswordHash { get; set; } = "";

    public string Role { get; set; } = "Standard"; // Admin, Standard
    public bool Active { get; set; } = true;

    // Managers see, add, edit and delete everyone's time. Set per person, on top of the role; Admin always can.
    public bool IsManager { get; set; }

    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LastLoginAt { get; set; }

    // Wrong passwords in a row and the lockout they caused (see AuthService.LockoutFor).
    public int FailedLogins { get; set; }
    public DateTime? LockedUntil { get; set; }
}
