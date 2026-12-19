using System;
using System.IO;

namespace HandyPaperForces.Data;

/// <summary>
/// A tiny bootstrap config file that lives at a FIXED, well-known location (unlike the data
/// folder it points at, which can be relocated). Holds the optional custom data folder path
/// so AppDbContext knows where to look before anything else is set up.
/// </summary>
public static class AppConfig
{
    private static string ConfigDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HandyPaperForces");

    private static string ConfigFile => Path.Combine(ConfigDir, "datalocation.txt");
    private static string RememberedUserFile => Path.Combine(ConfigDir, "remembered-user.txt");

    public static string? GetCustomDataRoot()
    {
        try
        {
            if (File.Exists(ConfigFile))
            {
                var path = File.ReadAllText(ConfigFile).Trim();
                if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                    return path;
            }
        }
        catch { /* fall back to default */ }
        return null;
    }

    public static void SetCustomDataRoot(string path)
    {
        Directory.CreateDirectory(ConfigDir);
        File.WriteAllText(ConfigFile, path);
    }

    public static void ClearCustomDataRoot()
    {
        if (File.Exists(ConfigFile)) File.Delete(ConfigFile);
    }

    /// <summary>"Keep me logged in": the Id of the user to sign in as automatically on the next
    /// launch, skipping the login screen entirely. Cleared on Sign out, or if "Remember me"
    /// wasn't checked at login.</summary>
    public static int? GetRememberedUserId()
    {
        try
        {
            if (File.Exists(RememberedUserFile) && int.TryParse(File.ReadAllText(RememberedUserFile).Trim(), out var id))
                return id;
        }
        catch { /* treat as not remembered */ }
        return null;
    }

    public static void SetRememberedUserId(int id)
    {
        Directory.CreateDirectory(ConfigDir);
        File.WriteAllText(RememberedUserFile, id.ToString());
    }

    public static void ClearRememberedUser()
    {
        try { if (File.Exists(RememberedUserFile)) File.Delete(RememberedUserFile); } catch { /* best-effort */ }
    }

    // ---- Per-computer preferences (theme, auto-lock) ----
    private static string ThemeFile => Path.Combine(ConfigDir, "theme.txt");
    private static string AutoLockFile => Path.Combine(ConfigDir, "autolock.txt");

    /// <summary>"System", "Light" or "Dark".</summary>
    public static string GetTheme()
    {
        try
        {
            if (File.Exists(ThemeFile))
            {
                var t = File.ReadAllText(ThemeFile).Trim();
                if (t is "System" or "Light" or "Dark") return t;
            }
        }
        catch { }
        return "Light";
    }

    public static void SetTheme(string theme)
    {
        Directory.CreateDirectory(ConfigDir);
        File.WriteAllText(ThemeFile, theme);
    }

    /// <summary>Minutes of inactivity before the app locks; 0 = never.</summary>
    public static int GetAutoLockMinutes()
    {
        try
        {
            if (File.Exists(AutoLockFile) && int.TryParse(File.ReadAllText(AutoLockFile).Trim(), out var m) && m >= 0)
                return m;
        }
        catch { }
        return 0;
    }

    public static void SetAutoLockMinutes(int minutes)
    {
        Directory.CreateDirectory(ConfigDir);
        File.WriteAllText(AutoLockFile, minutes.ToString());
    }
}
