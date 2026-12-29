using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace MettleShopManager.Services;

public static class AuthService
{
    /// <summary>PBKDF2-SHA256 work factor for new hashes (OWASP 2023+ guidance). Older hashes
    /// keep working and are upgraded the next time that password is entered correctly.</summary>
    public const int Iterations = 600_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public const int MinPasswordLength = 8;

    /// <summary>Failed sign-ins (or recovery-key tries) allowed before a lockout starts.</summary>
    public const int MaxFailures = 5;

    /// <summary>Hashes a password with a random salt using PBKDF2. Stored as "{iterations}.{salt}.{hash}" (base64).</summary>
    public static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool VerifyPassword(string password, string stored)
    {
        try
        {
            var parts = stored.Split('.');
            if (parts.Length != 3) return false;

            int iterations = int.Parse(parts[0]);
            if (iterations < 1 || iterations > 10_000_000) return false;
            var salt = Convert.FromBase64String(parts[1]);
            var expectedHash = Convert.FromBase64String(parts[2]);

            var actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedHash.Length);
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>True when a stored hash uses fewer rounds than <see cref="Iterations"/> and should be re-made.</summary>
    public static bool NeedsRehash(string stored)
    {
        var dot = stored.IndexOf('.');
        return dot <= 0 || !int.TryParse(stored[..dot], out var n) || n < Iterations;
    }

    /// <summary>Null when the password is acceptable, otherwise the message to show.</summary>
    public static string? PasswordProblem(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            return $"Password must be at least {MinPasswordLength} characters.";
        if (string.IsNullOrWhiteSpace(password))
            return "Password can't be only spaces.";
        return null;
    }

    public static bool IsWeak(string? password) => PasswordProblem(password) != null;

    /// <summary>How long to lock after this many failures in a row: none below <see cref="MaxFailures"/>,
    /// then 5 minutes, doubling with each further miss, capped at one hour.</summary>
    public static TimeSpan LockoutFor(int failures)
    {
        if (failures < MaxFailures) return TimeSpan.Zero;
        var minutes = 5 * Math.Pow(2, Math.Min(failures - MaxFailures, 4));
        return TimeSpan.FromMinutes(Math.Min(60, minutes));
    }

    public static string LockedMessage(DateTime until, DateTime now)
    {
        var mins = Math.Max(1, (int)Math.Ceiling((until - now).TotalMinutes));
        return $"Too many wrong tries. Try again in {mins} minute{(mins == 1 ? "" : "s")}.";
    }

    // Usernames that don't exist get the same counting and lockout as real ones (kept in
    // memory only), so the login screen doesn't reveal which usernames are real.
    private static readonly Dictionary<string, (int Fails, DateTime? Until)> _unknown = new();

    public static DateTime? UnknownUserLockedUntil(string name, DateTime now)
    {
        lock (_unknown)
            return _unknown.TryGetValue(name, out var s) && s.Until > now ? s.Until : null;
    }

    public static void UnknownUserFailed(string name, DateTime now)
    {
        lock (_unknown)
        {
            _unknown.TryGetValue(name, out var s);
            var fails = s.Fails + 1;
            var span = LockoutFor(fails);
            _unknown[name] = (fails, span > TimeSpan.Zero ? now + span : null);
        }
    }
}
