using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.Services;

/// <summary>Holds the logged-in user for the lifetime of the app session.</summary>
public static class CurrentSession
{
    private static User? _currentUser;
    public static User? CurrentUser { get => _currentUser; set { _currentUser = value; ViewAsRole = null; PageAccess.Reset(); } }

    /// <summary>An admin previewing the program as another role (Bookkeeper, Production, Sales...):
    /// pages, sidebar, dashboard and buttons follow that role until switched back. Null = their own view.</summary>
    public static string? ViewAsRole { get; private set; }
    public static void SetViewAs(string? role)
    {
        ViewAsRole = RealIsAdmin && !string.IsNullOrWhiteSpace(role) && role != "Admin" ? role : null;
        PageAccess.Reset();
    }

    /// <summary>The role the program is showing (the view-as role while previewing).</summary>
    public static string EffectiveRole => ViewAsRole ?? CurrentUser?.Role ?? "";
    public static bool IsAdmin => EffectiveRole == "Admin";
    /// <summary>The signed-in person really is an Admin (even while viewing as another role).</summary>
    public static bool RealIsAdmin => CurrentUser?.Role == "Admin";

    /// <summary>Checks, against the database (not just the cached login), that the signed-in
    /// person is still an active Admin before an Admin-only action runs. Hidden buttons are not
    /// the only gate: every Admin action calls this. Shows a message and returns false if not.</summary>
    public static bool RequireAdmin(string action, bool quiet = false)
    {
        bool ok = false;
        try
        {
            if (CurrentUser is User me)
            {
                using var db = new AppDbContext();
                var row = db.Users.Where(u => u.Id == me.Id).Select(u => new { u.Role, u.Active }).FirstOrDefault();
                ok = row != null && row.Active && row.Role == "Admin";
                if (row != null) me.Role = row.Role;
            }
        }
        catch { ok = false; }

        if (!ok && !quiet)
        {
            try
            {
                MessageBox.Show($"Only an Admin can {action}.", "Admin only", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch { }
        }
        return ok;
    }
}
