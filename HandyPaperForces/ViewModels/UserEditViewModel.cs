using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;

namespace HandyPaperForces.ViewModels;

public class UserEditViewModel : ViewModelBase
{
    private readonly int _id;
    public bool IsNew => _id == 0;

    private string _username = "";
    public string Username { get => _username; set => Set(ref _username, value); }

    /// <summary>Every role the admin has set up (Team > Roles), Admin first.</summary>
    public System.Collections.Generic.List<string> RoleOptions { get; } = LoadRoleNames();

    private static System.Collections.Generic.List<string> LoadRoleNames()
    {
        try
        {
            using var db = new AppDbContext();
            var names = db.AppRoles.Select(r => r.Name).ToList();
            foreach (var builtIn in new[] { "Admin", "Standard" }) if (!names.Contains(builtIn)) names.Add(builtIn);
            return names.OrderBy(n => n == "Admin" ? 0 : 1).ThenBy(n => n).ToList();
        }
        catch { return new() { "Admin", "Standard" }; }
    }

    private string _role = "Standard";
    public string Role
    {
        get => _role;
        set
        {
            Set(ref _role, value);
            foreach (var n in new[] { nameof(CanSetManager), nameof(ManagerTicked), nameof(ManagerHint) }) OnPropertyChanged(n);
        }
    }

    private bool _isManager;
    public bool IsManager { get => _isManager; set { if (Set(ref _isManager, value)) OnPropertyChanged(nameof(ManagerTicked)); } }
    /// <summary>An Admin can already do everything a manager can, so the box doesn't apply.</summary>
    public bool CanSetManager => Role != "Admin";
    /// <summary>What the box shows: always ticked for an Admin. The person's own setting is kept, for when the role changes.</summary>
    public bool ManagerTicked { get => !CanSetManager || IsManager; set { if (CanSetManager) IsManager = value; } }
    public string ManagerHint => CanSetManager
        ? "Sees, adds, edits and deletes everyone's time. Without it, a person sees only their own time and clocks only themselves in and out."
        : "Always on for an Admin: Admins already see and edit everyone's time. To choose it yourself, pick another role.";

    private bool _active = true;
    public bool Active { get => _active; set => Set(ref _active, value); }

    public ObservableCollection<Employee> Employees { get; } = new();

    private Employee? _selectedEmployee;
    public Employee? SelectedEmployee { get => _selectedEmployee; set => Set(ref _selectedEmployee, value); }

    public UserEditViewModel(User user)
    {
        _id = user.Id;

        using var db = new AppDbContext();
        foreach (var e in db.Employees.OrderBy(e => e.Name))
            Employees.Add(e);

        Username = user.Username;
        Role = string.IsNullOrWhiteSpace(user.Role) ? "Standard" : user.Role;
        IsManager = user.IsManager;
        Active = user.Id == 0 ? true : user.Active;
        if (user.EmployeeId is int eid) _selectedEmployee = Employees.FirstOrDefault(e => e.Id == eid);
    }

    /// <summary>Ticks or unticks Manager for a user straight from the Users list. Returns what went wrong, or null.</summary>
    public static string? SetManager(int userId, bool manager)
    {
        if (!CurrentSession.RequireAdmin("change user accounts", quiet: true))
            return "Only an Admin can change user accounts.";
        using var db = new AppDbContext();
        var u = db.Users.Find(userId);
        if (u == null) return "That user no longer exists.";
        if (!u.CanSetManager) return "An Admin always has the Manager rights.";
        u.IsManager = manager;
        db.SaveChanges();
        return null;
    }

    /// <summary>password/confirmPassword: required for a new user; optional for an edit (leave blank to keep the current password).</summary>
    public string? Save(string password, string confirmPassword)
    {
        if (string.IsNullOrWhiteSpace(Username))
            return "Username is required.";

        if (IsNew && string.IsNullOrEmpty(password))
            return "Password is required for a new user.";

        if (!string.IsNullOrEmpty(password) && password != confirmPassword)
            return "Passwords don't match.";

        if (!string.IsNullOrEmpty(password) && AuthService.PasswordProblem(password) is string bad)
            return bad;

        if (!CurrentSession.RequireAdmin("change user accounts", quiet: true))
            return "Only an Admin can change user accounts.";

        using var db = new AppDbContext();

        var lowered = Username.Trim().ToLower();
        var duplicate = db.Users.FirstOrDefault(u => u.Username.ToLower() == lowered && u.Id != _id);
        if (duplicate != null)
            return "That username is already taken.";

        // Never leave the program without an active Admin (the recovery key only resets Admin
        // accounts, so that would lock everyone out of Settings for good).
        if (!(Role == "Admin" && Active) && !db.Users.Any(u => u.Id != _id && u.Role == "Admin" && u.Active))
            return "At least one active Admin account is needed. Make another user an Admin first.";
        if (!Active && _id != 0 && _id == Services.CurrentSession.CurrentUser?.Id)
            return "You can't deactivate the account you're signed in with.";

        User entity = _id == 0 ? new User() : db.Users.Find(_id) ?? new User();

        if (_id != 0 && (!Active || Role != entity.Role || !string.IsNullOrEmpty(password)))
            RememberedSignInService.CancelAll(db, _id);

        entity.Username = Username.Trim();
        entity.Role = Role;
        entity.IsManager = IsManager;
        entity.Active = Active;
        entity.EmployeeId = SelectedEmployee?.Id;

        if (!string.IsNullOrEmpty(password))
            entity.PasswordHash = AuthService.HashPassword(password);

        // An Admin saving the account also clears any lockout from wrong passwords.
        entity.FailedLogins = 0;
        entity.LockedUntil = null;

        if (_id == 0) db.Users.Add(entity);
        db.SaveChanges();
        return null;
    }
}
