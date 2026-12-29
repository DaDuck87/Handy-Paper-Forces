using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MettleShopManager.Data;

namespace MettleShopManager.Services;

/// <summary>
/// Knows which other PCs (or other copies of the program) have the same data folder open.
/// Each running copy keeps a small file open in &lt;data folder&gt;\sessions; Windows (and network
/// shares) won't let anyone delete a file another program holds open, so a file that CAN be
/// opened exclusively belongs to a copy that has closed or crashed and is cleaned up.
/// </summary>
public static class SessionPresence
{
    private static FileStream? _mine;

    private static string Folder
    {
        get
        {
            var f = Path.Combine(AppDbContext.DataFolder, "sessions");
            Directory.CreateDirectory(f);
            return f;
        }
    }

    public static void Start(string userName)
    {
        try
        {
            var path = Path.Combine(Folder, $"{Clean(AppDbContext.MachineName)}-{Environment.ProcessId}-{AppDbContext.SessionId}.session");
            _mine = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read, 4096, FileOptions.DeleteOnClose);
            var text = $"{AppDbContext.MachineName}\n{userName}\n{DateTime.Now:o}\n";
            var bytes = System.Text.Encoding.UTF8.GetBytes(text);
            _mine.Write(bytes, 0, bytes.Length);
            _mine.Flush(true);
        }
        catch { /* presence is a courtesy -- never block the program */ }
    }

    public static void Stop()
    {
        try { _mine?.Dispose(); } catch { }
        _mine = null;
    }

    /// <summary>"OFFICE-PC (Ryan)" for every other running copy using this data folder.</summary>
    public static List<string> Others()
    {
        var list = new List<string>();
        try
        {
            foreach (var f in Directory.GetFiles(Folder, "*.session"))
            {
                if (_mine != null && string.Equals(f, _mine.Name, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    // Opens only if nobody holds it: a leftover from a copy that closed or crashed.
                    using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                    try { File.Delete(f); } catch { }
                }
                catch (IOException)
                {
                    try
                    {
                        using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var r = new StreamReader(s);
                        var machine = r.ReadLine() ?? "another PC";
                        var user = r.ReadLine() ?? "";
                        var label = machine.Equals(AppDbContext.MachineName, StringComparison.OrdinalIgnoreCase) ? "another window on this PC" : machine;
                        list.Add(string.IsNullOrWhiteSpace(user) ? label : $"{label} ({user})");
                    }
                    catch { list.Add("another PC"); }
                }
                catch { }
            }
        }
        catch { }
        return list.Distinct().ToList();
    }

    /// <summary>True when the data folder sits inside a cloud-sync folder (OneDrive, Dropbox, ...).
    /// Those sync whole files and can corrupt a database two PCs use at the same time.</summary>
    public static string? CloudSyncName(string folder)
    {
        var f = folder.Replace('/', '\\');
        foreach (var name in new[] { "OneDrive", "Dropbox", "Google Drive", "GoogleDrive", "My Drive", "iCloudDrive", "iCloud Drive", "Box Sync", "pCloud" })
            if (f.IndexOf("\\" + name, StringComparison.OrdinalIgnoreCase) >= 0) return name;
        return null;
    }

    private static string Clean(string s) => new string(s.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
}
