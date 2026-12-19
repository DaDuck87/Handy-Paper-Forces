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
}
