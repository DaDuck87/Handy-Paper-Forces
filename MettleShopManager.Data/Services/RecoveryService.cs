using System;
using System.Linq;
using System.Security.Cryptography;
using MettleShopManager.Data;

namespace MettleShopManager.Services;

/// <summary>The owner recovery key: making one, and using it to reset an Admin's password.
/// Wrong keys count toward the same lockout as wrong passwords.</summary>
public static class RecoveryService
{
    public static string Normalize(string key) =>
        new string((key ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    /// <summary>A new random key like ABCD-EFGH-JKLM-NPQR (no 0/O/1/I). Only its hash is stored;
    /// the returned text is shown once. Replaces any earlier key and clears a key lockout.</summary>
    public static string CreateKey(int companyId = 1)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var chars = new char[16];
        for (int i = 0; i < chars.Length; i++) chars[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        var key = string.Join("-", Enumerable.Range(0, 4).Select(g => new string(chars, g * 4, 4)));
        using var db = new AppDbContext();
        var company = db.Companies.Find(companyId) ?? throw new InvalidOperationException("Company information is missing.");
        company.RecoveryKeyHash = AuthService.HashPassword(Normalize(key));
        company.RecoveryFailures = 0;
        company.RecoveryLockedUntil = null;
        db.SaveChanges();
        return key;
    }

    /// <summary>Resets an Admin's password with the recovery key. Returns null on success, or the message to show.</summary>
    public static string? ResetPassword(string username, string key, string newPassword, string confirmPassword, DateTime? now = null)
    {
        var at = now ?? DateTime.Now;
        if (AuthService.PasswordProblem(newPassword) is string bad) return bad;
        if (newPassword != confirmPassword) return "Passwords don't match.";

        using var db = new AppDbContext();
        var company = db.Companies.FirstOrDefault();
        if (company == null || string.IsNullOrEmpty(company.RecoveryKeyHash))
            return "No recovery key has been set up for this company.";
        if (company.RecoveryLockedUntil is DateTime until && until > at)
            return AuthService.LockedMessage(until, at);

        if (!AuthService.VerifyPassword(Normalize(key), company.RecoveryKeyHash))
        {
            company.RecoveryFailures++;
            var span = AuthService.LockoutFor(company.RecoveryFailures);
            company.RecoveryLockedUntil = span > TimeSpan.Zero ? at + span : null;
            AppDbContext.CurrentUserName = "(recovery key)";
            db.SaveChanges();
            AppDbContext.CurrentUserName = "";
            if (company.RecoveryFailures == AuthService.MaxFailures)
                AppDbContext.LogActivity("(recovery key)", $"Password reset locked after {AuthService.MaxFailures} wrong recovery keys");
            return company.RecoveryLockedUntil is DateTime lu ? AuthService.LockedMessage(lu, at) : "That recovery key isn't right.";
        }

        var lowered = (username ?? "").Trim().ToLower();
        var user = db.Users.FirstOrDefault(u => u.Username.ToLower() == lowered);
        if (user == null || user.Role != "Admin") return "No Admin account with that username.";

        AppDbContext.CurrentUserName = "(recovery key)";
        user.PasswordHash = AuthService.HashPassword(newPassword);
        user.Active = true;
        user.FailedLogins = 0;
        user.LockedUntil = null;
        RememberedSignInService.CancelAll(db, user.Id);
        company.RecoveryFailures = 0;
        company.RecoveryLockedUntil = null;
        db.SaveChanges();
        AppDbContext.CurrentUserName = "";
        return null;
    }
}
