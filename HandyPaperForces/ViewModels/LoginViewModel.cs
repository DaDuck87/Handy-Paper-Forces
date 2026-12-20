using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;

namespace HandyPaperForces.ViewModels;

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

    /// <summary>Returns the logged-in user, or null if the credentials didn't match.</summary>
    public User? TryLogin(string password)
    {
        using var db = new AppDbContext();
        var name = Username.Trim().ToLower();
        var user = db.Users.FirstOrDefault(u => u.Username.ToLower() == name && u.Active);
        if (user == null || !AuthService.VerifyPassword(password, user.PasswordHash))
        {
            ErrorText = "Incorrect username or password.";
            return null;
        }

        user.LastLoginAt = System.DateTime.Now;
        db.SaveChanges();
        return user;
    }

    /// <summary>First-run only: creates the initial Admin account.</summary>
    public User? CreateFirstAdmin(string password, string confirmPassword)
    {
        if (string.IsNullOrWhiteSpace(Username))
        {
            ErrorText = "Please choose a username.";
            return null;
        }
        if (string.IsNullOrEmpty(password) || password.Length < 4)
        {
            ErrorText = "Password must be at least 4 characters.";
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
