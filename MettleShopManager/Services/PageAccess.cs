using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.Services;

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
        new("changeorders", "Change Orders", "Sales & Clients"),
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
        new("timeapprovals", "Time Approvals", "Financial"),
        new("mileage", "Mileage", "Financial"),
        new("jobprofit", "Job Profit", "Financial"),
        new("reports", "Reports", "Financial"),
        new("accountantreport", "Accountant Report", "Financial"),
        new("report1099", "1099 Report", "Financial"),
        new("employees", "Employees", "Team"),
        new("timeclock", "Time Clock", "Team"),
        new("settings", "Settings (theme and auto-lock; company settings are Admin only)", "Settings"),
        new("search", "Search (finds records on every page)", "Other"),
    };

    /// <summary>Sidebar section key -> its pages.</summary>
    public static readonly Dictionary<string, string[]> SectionPages = new()
    {
        ["sales"] = new[] { "clients", "estimates", "invoices", "documents", "recurring", "changeorders", "rfqs", "rfis" },
        ["jobs"] = new[] { "projects", "schedule", "workorders", "calendar" },
        ["purchasing"] = new[] { "vendors", "purchaseorders", "parts", "houseparts", "stock", "reservations" },
        ["manufacturing"] = new[] { "components", "assemblies", "systemtypes", "timeestimates" },
        ["financial"] = new[] { "financeoverview", "expenses", "araging", "payrollruns", "timeapprovals", "mileage", "jobprofit", "reports", "accountantreport", "report1099" },
        ["team"] = new[] { "employees", "timeclock" },
        ["settings"] = new[] { "settings" },
    };

    /// <summary>Pages only Admin may open, whatever a role says.</summary>
    public static readonly HashSet<string> AdminOnly = new() { "users", "roles", "datasettings" };

    /// <summary>Record kind (named as in the global search) -> the pages that let a role open it. Any one of them is enough:
    /// a page is listed when showing that kind of record is what the page is for.</summary>
    private static readonly Dictionary<string, string[]> RecordPages = new()
    {
        ["Client"] = new[] { "clients" },
        ["Vendor"] = new[] { "vendors" },
        ["Invoice"] = new[] { "invoices", "recurring" },
        ["Estimate"] = new[] { "estimates", "documents" },
        ["Work Order"] = new[] { "workorders", "documents" },
        ["Project"] = new[] { "projects", "schedule", "documents" },
        ["Purchase Order"] = new[] { "purchaseorders", "documents" },
        ["RFQ"] = new[] { "rfqs", "documents" },
        ["RFI"] = new[] { "rfis", "documents" },
        ["Change Order"] = new[] { "changeorders" },
        ["Part"] = new[] { "parts", "stock" },
        ["House Part"] = new[] { "houseparts", "stock" },
        ["Employee"] = new[] { "employees" },
        ["Expense"] = new[] { "expenses" },
        ["Component"] = new[] { "components" },
        ["Assembly"] = new[] { "assemblies" },
        ["Time Estimate"] = new[] { "timeestimates" },
        ["Payroll Run"] = new[] { "payrollruns" },
        ["Mileage"] = new[] { "mileage" },
    };

    /// <summary>May the signed-in person open this kind of record, wherever the link to it is?</summary>
    public static bool CanOpenRecord(string kind) =>
        CurrentSession.IsAdmin || (kind == "Time Clock Entry" ? CanManageTime : RecordPages.TryGetValue(kind, out var pages) && pages.Any(CanOpen));

    /// <summary>What clients owe: for roles that have invoices or AR aging.</summary>
    public static bool CanSeeReceivables => CanOpenRecord("Invoice") || CanOpen("araging");
    /// <summary>A project's money in and out, and its labor cost.</summary>
    public static bool CanSeeProjectMoney => CanOpen("financeoverview") || CanOpen("jobprofit");
    /// <summary>A project's price (contract value and estimate sheet): also for roles that quote or bill the work.</summary>
    public static bool CanSeeProjectPrice => CanSeeProjectMoney || CanOpenRecord("Estimate") || CanOpenRecord("Invoice") || CanOpenRecord("Change Order");
    /// <summary>Job labor rates and labor cost, wherever hours are listed: same roles as a project's labor cost.</summary>
    public static bool CanSeeLaborCost => CanSeeProjectMoney;
    /// <summary>See, add, edit and delete other people's hours: Admin, and users ticked as Manager under Team &gt; Users
    /// (whatever their role). Everyone else sees and clocks only their own time. "View as" shows a role, so no manager.</summary>
    public static bool CanManageTime => CurrentSession.IsAdmin || (CurrentSession.ViewAsRole == null && CurrentSession.CurrentUser?.IsManager == true);
    /// <summary>The financial team: approve or reject changes managers make to recorded time.</summary>
    public static bool CanApproveTime => CanOpen("timeapprovals");
    /// <summary>What payroll costs, totals included: only roles that have Payroll Runs.</summary>
    public static bool CanSeePayroll => CanOpen("payrollruns");
    /// <summary>Making a new invoice or estimate needs that page itself.</summary>
    public static bool CanCreateInvoices => CanOpen("invoices");
    public static bool CanCreateEstimates => CanOpen("estimates");
    /// <summary>The saved-PDF folders in File Explorer hold every kind of document, invoices included, so they need Documents and Invoices.</summary>
    public static bool CanOpenDocumentFolders => CanOpen("documents") && CanOpen("invoices");
    /// <summary>May the role see this report (ReportDef.Id) on the Reports page? Pay needs Payroll Runs, 1099 needs the 1099 Report,
    /// and Labor Hours lists everyone's time.</summary>
    public static bool CanSeeReport(string id) => id switch
    {
        "pr" or "tp" => CanSeePayroll,    // Tax Planning works from net cash after payroll
        "sub" => CanOpen("report1099"),
        "lab" => CanSeeLaborCost && CanManageTime,
        _ => true,
    };
    /// <summary>Subcontractors' tax IDs (SSN or EIN).</summary>
    public static bool CanSeeTaxIds => CanOpen("report1099");

    /// <summary>Pages a new Standard role doesn't get: pay, payroll and tax IDs. An Admin can tick them under Team > Roles.</summary>
    private static readonly HashSet<string> NotStandard = new() { "payrollruns", "timeapprovals", "report1099", "employees" };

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
                ? (role == StandardRole ? All.Select(p => p.Key).Where(k => !NotStandard.Contains(k)).ToHashSet() : new HashSet<string>())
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
        var role = CurrentSession.EffectiveRole;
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
