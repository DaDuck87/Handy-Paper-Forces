using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;

namespace MettleShopManager.ViewModels;

public class LoginViewModel : ViewModelBase
{
    /// <summary>True when no user accounts exist yet -- the window switches to "create the first admin account" mode.</summary>
    public bool IsFirstRun { get; }

    private string _username = "";
    public string Username { get => _username; set => Set(ref _username, value); }

    private string _errorText = "";
    public string ErrorText { get => _errorText; set => Set(ref _errorText, value); }

    public LoginViewModel()
    {
        using var db = new AppDbContext();
        IsFirstRun = !db.Users.Any();
    }

    /// <summary>Set by <see cref="TryLogin"/> when the password that was just used is shorter than
    /// the current minimum; the login window then asks for a new one before letting them in.</summary>
    public bool MustChangePassword { get; private set; }

    /// <summary>Returns the logged-in user, or null if the credentials didn't match or the
    /// account is locked after too many wrong tries.</summary>
    public User? TryLogin(string password)
    {
        MustChangePassword = false;
        var now = System.DateTime.Now;
        using var db = new AppDbContext();
        var name = Username.Trim().ToLower();
        var user = db.Users.FirstOrDefault(u => u.Username.ToLower() == name && u.Active);

        if (user == null)
        {
            if (AuthService.UnknownUserLockedUntil(name, now) is System.DateTime u0)
            {
                ErrorText = AuthService.LockedMessage(u0, now);
                return null;
            }
            AuthService.UnknownUserFailed(name, now);
            ErrorText = AuthService.UnknownUserLockedUntil(name, now) is System.DateTime u1
                ? AuthService.LockedMessage(u1, now)
                : "Incorrect username or password.";
            return null;
        }

        if (user.LockedUntil is System.DateTime until && until > now)
        {
            ErrorText = AuthService.LockedMessage(until, now);
            return null;
        }

        if (!AuthService.VerifyPassword(password, user.PasswordHash))
        {
            user.FailedLogins++;
            var span = AuthService.LockoutFor(user.FailedLogins);
            user.LockedUntil = span > System.TimeSpan.Zero ? now + span : null;
            db.SaveChanges();
            if (user.FailedLogins == AuthService.MaxFailures)
                AppDbContext.LogActivity(user.Username, $"Account locked after {AuthService.MaxFailures} wrong passwords");
            ErrorText = user.LockedUntil is System.DateTime lu
                ? AuthService.LockedMessage(lu, now)
                : "Incorrect username or password.";
            return null;
        }

        user.FailedLogins = 0;
        user.LockedUntil = null;
        if (AuthService.NeedsRehash(user.PasswordHash))
        {
            user.PasswordHash = AuthService.HashPassword(password); // upgrade to the stronger hash
            db.SuppressTracking = true; // same password, just stored more strongly -- no log line
        }
        user.LastLoginAt = now;
        db.SaveChanges();
        MustChangePassword = AuthService.IsWeak(password);
        return user;
    }

    /// <summary>Sets a new password for a signed-in user. Returns an error message or null.</summary>
    public static string? ChangePassword(int userId, string currentPassword, string password, string confirmPassword)
    {
        if (AuthService.PasswordProblem(password) is string bad) return bad;
        if (password != confirmPassword) return "Passwords don't match.";
        if (password == currentPassword) return "Pick a password different from the old one.";
        using var db = new AppDbContext();
        var user = db.Users.Find(userId);
        if (user == null) return "That account no longer exists.";
        user.PasswordHash = AuthService.HashPassword(password);
        user.FailedLogins = 0;
        user.LockedUntil = null;
        RememberedSignInService.CancelAll(db, user.Id);
        db.SaveChanges();
        return null;
    }

    /// <summary>First-run only: creates the initial Admin account.</summary>
    public User? CreateFirstAdmin(string password, string confirmPassword)
    {
        if (string.IsNullOrWhiteSpace(Username))
        {
            ErrorText = "Please choose a username.";
            return null;
        }
        if (AuthService.PasswordProblem(password) is string bad)
        {
            ErrorText = bad;
            return null;
        }
        if (password != confirmPassword)
        {
            ErrorText = "Passwords don't match.";
            return null;
        }

        using var db = new AppDbContext();
        var user = new User
        {
            Username = Username.Trim(),
            PasswordHash = AuthService.HashPassword(password),
            Role = "Admin",
            Active = true,
            LastLoginAt = System.DateTime.Now
        };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }
}
