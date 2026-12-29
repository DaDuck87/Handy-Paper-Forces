using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.Services;

/// <summary>"Keep me logged in": a long random code kept on this PC and checked against its hash in the
/// database. It expires, works only for the PC and Windows account it was made on, and is cancelled by
/// signing out, auto-lock, a password change, a role change or deactivating the user.</summary>
public static class RememberedSignInService
{
    public const int Days = 30;

    public static void Remember(int userId, DateTime? now = null)
    {
        Forget();
        var at = now ?? DateTime.Now;
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        using (var db = new AppDbContext { SuppressTracking = true })
        {
            db.RememberedSignIns.RemoveRange(db.RememberedSignIns.Where(r => r.ExpiresAt <= at));
            db.RememberedSignIns.Add(new RememberedSignIn
            {
                UserId = userId, TokenHash = Hash(code), Pc = AppDbContext.ThisPc, CreatedAt = at, ExpiresAt = at.AddDays(Days),
            });
            db.SaveChanges();
        }
        AppConfig.SetSignInCode(code);
    }

    /// <summary>The user this PC may sign in without a password, or null (and the saved code is dropped).</summary>
    public static User? Find(DateTime? now = null)
    {
        AppConfig.ClearOldRememberedUser(); // earlier versions kept a bare user number, which proves nothing
        var code = AppConfig.GetSignInCode();
        if (code == null) return null;
        var at = now ?? DateTime.Now;
        var hash = Hash(code);
        var pc = AppDbContext.ThisPc;
        using (var db = new AppDbContext())
        {
            var row = db.RememberedSignIns.FirstOrDefault(r => r.TokenHash == hash && r.Pc == pc && r.ExpiresAt > at);
            var user = row == null ? null : db.Users.FirstOrDefault(u => u.Id == row.UserId && u.Active);
            if (user != null) return user;
        }
        Forget();
        return null;
    }

    /// <summary>Forgets the sign-in saved on this PC.</summary>
    public static void Forget()
    {
        var code = AppConfig.GetSignInCode();
        AppConfig.ClearSignInCode();
        AppConfig.ClearOldRememberedUser();
        if (code == null) return;
        try
        {
            var hash = Hash(code);
            using var db = new AppDbContext { SuppressTracking = true };
            db.RememberedSignIns.RemoveRange(db.RememberedSignIns.Where(r => r.TokenHash == hash));
            db.SaveChanges();
        }
        catch { /* the code is gone from this PC either way, and the row expires */ }
    }

    /// <summary>Cancels a user's saved sign-ins on every PC. The caller saves the changes.</summary>
    public static void CancelAll(AppDbContext db, int userId) =>
        db.RememberedSignIns.RemoveRange(db.RememberedSignIns.Where(r => r.UserId == userId));

    private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
