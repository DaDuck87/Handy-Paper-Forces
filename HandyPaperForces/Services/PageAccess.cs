using System;
using System.Collections.Generic;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;

namespace HandyPaperForces.Services;

/// <summary>
/// Which pages a role may open. Every page has a key; a role lists the keys it may open. Admin opens
/// everything (and is the only role that can manage users, roles and backups). The dashboard is always open.
/// </summary>
public static class PageAccess
{
    public record Page(string Key, string Title, string Section);

    /// <summary>Every page a role can be given, by sidebar section, in sidebar order.</summary>
    public static readonly Page[] All =
    {
        new("clients", "Clients", "Sales & Clients"),
        new("estimates", "Estimates", "Sales & Clients"),
        new("invoices", "Invoices", "Sales & Clients"),
        new("documents", "Documents (all folders)", "Sales & Clients"),
        new("recurring", "Recurring invoices", "Sales & Clients"),
        new("rfqs", "RFQs", "Sales & Clients"),
        new("rfis", "RFIs", "Sales & Clients"),
        new("projects", "Projects", "Projects & Work"),
        new("schedule", "Schedule (all projects)", "Projects & Work"),
        new("workorders", "Work Orders", "Projects & Work"),
        new("calendar", "Calendar", "Projects & Work"),
        new("vendors", "Vendors", "Purchasing & Inventory"),
        new("purchaseorders", "Purchase Orders", "Purchasing & Inventory"),
        new("parts", "Parts", "Purchasing & Inventory"),
        new("houseparts", "House Parts", "Purchasing & Inventory"),
        new("stock", "Inventory", "Purchasing & Inventory"),
        new("reservations", "Reservations", "Purchasing & Inventory"),
        new("components", "Components", "Manufacturing"),
        new("assemblies", "Assemblies", "Manufacturing"),
        new("systemtypes", "System Types", "Manufacturing"),
        new("timeestimates", "Time Estimates", "Manufacturing"),
        new("financeoverview", "Overview", "Financial"),
        new("expenses", "Expenses", "Financial"),
        new("araging", "AR Aging", "Financial"),
        new("payrollruns", "Payroll Runs", "Financial"),
        new("mileage", "Mileage", "Financial"),
        new("jobprofit", "Job Profit", "Financial"),
        new("reports", "Reports", "Financial"),
        new("accountantreport", "Accountant Report", "Financial"),
        new("report1099", "1099 Report", "Financial"),
        new("employees", "Employees", "Team"),
        new("timeclock", "Time Clock", "Team"),
        new("clockedin", "Who's clocked in (list on the Team page)", "Team"),
        new("settings", "Settings (company, rates, shop hours, theme)", "Settings"),
        new("search", "Search (finds records on every page)", "Other"),
    };

    /// <summary>Sidebar section key -> its pages.</summary>
    public static readonly Dictionary<string, string[]> SectionPages = new()
    {
        ["sales"] = new[] { "clients", "estimates", "invoices", "documents", "recurring", "rfqs", "rfis" },
        ["jobs"] = new[] { "projects", "schedule", "workorders", "calendar" },
        ["purchasing"] = new[] { "vendors", "purchaseorders", "parts", "houseparts", "stock", "reservations" },
        ["manufacturing"] = new[] { "components", "assemblies", "systemtypes", "timeestimates" },
        ["financial"] = new[] { "financeoverview", "expenses", "araging", "payrollruns", "mileage", "jobprofit", "reports", "accountantreport", "report1099" },
        ["team"] = new[] { "employees", "timeclock" },
        ["settings"] = new[] { "settings" },
    };

    /// <summary>Pages only Admin may open, whatever a role says.</summary>
    public static readonly HashSet<string> AdminOnly = new() { "users", "roles", "datasettings" };

    public const string AdminRole = "Admin";
    public const string StandardRole = "Standard";

    private static (string Role, HashSet<string> Pages)? _cache;

    /// <summary>Forget the cached pages (after roles change or someone signs in).</summary>
    public static void Reset() => _cache = null;

    private static HashSet<string> PagesFor(string role)
    {
        if (_cache is { } c && c.Role == role) return c.Pages;
        HashSet<string> pages;
        try
        {
            using var db = new AppDbContext();
            var r = db.AppRoles.FirstOrDefault(x => x.Name == role);
            pages = r == null
                ? (role == StandardRole ? All.Select(p => p.Key).Where(k => k != "clockedin").ToHashSet() : new HashSet<string>())
                : Split(r.Pages);
        }
        catch { pages = new HashSet<string>(); }
        _cache = (role, pages);
        return pages;
    }

    public static HashSet<string> Split(string pages)
        => (pages ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>May the signed-in person open this page?</summary>
    public static bool CanOpen(string? key)
    {
        if (string.IsNullOrEmpty(key) || key == "dashboard") return true;
        if (CurrentSession.IsAdmin) return true;
        if (AdminOnly.Contains(key)) return false;
        var role = CurrentSession.CurrentUser?.Role ?? "";
        if (role == "") return false;
        return PagesFor(role).Contains(key);
    }

    /// <summary>Does the signed-in person have at least one page in this sidebar section?</summary>
    public static bool CanSeeSection(string section)
        => CurrentSession.IsAdmin || (SectionPages.TryGetValue(section, out var keys) && keys.Any(CanOpen));

    /// <summary>Role names for the user editor, Admin first.</summary>
    public static List<string> RoleNames()
    {
        try
        {
            using var db = new AppDbContext();
            var names = db.AppRoles.Select(r => r.Name).ToList();
            if (!names.Contains(AdminRole)) names.Add(AdminRole);
            if (!names.Contains(StandardRole)) names.Add(StandardRole);
            return names.OrderBy(n => n == AdminRole ? 0 : 1).ThenBy(n => n).ToList();
        }
        catch { return new List<string> { AdminRole, StandardRole }; }
    }
}
