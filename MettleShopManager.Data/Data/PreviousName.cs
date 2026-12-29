using System;
using System.IO;

namespace MettleShopManager.Data;

/// <summary>
/// Carries a PC over from the program's previous name: its folders, database, shortcuts and program files.
/// This is the only file that knows that name. Remove it (and what calls it) once every PC has been carried over.
/// Data is only ever renamed where it is, never copied or deleted, and until that has worked the program keeps
/// using it under the previous name.
/// </summary>
public static class PreviousName
{
    public const string Id = "HandyPaperForces";
    public const string ShortcutName = "Handy Paper Forces";
    public const string Database = "handypaperforces.db";
    public const string ExeName = Id + ".exe";
    public const string NewId = "MettleShopManager";
    public const string NewExeName = NewId + ".exe";

    /// <summary>The program's own files under the previous name.</summary>
    public static readonly string[] ProgramFiles =
        { ExeName, Id + ".dll", Id + ".Data.dll", Id + ".deps.json", Id + ".runtimeconfig.json" };

    /// <summary>The user's folder for the program in AppData: the one with the previous name for as long as that holds the data.</summary>
    public static string HomeFolder(string appData)
    {
        string old = Path.Combine(appData, Id), now = Path.Combine(appData, NewId);
        return InUse(old) && !InUse(now) ? old : now;
    }

    private static bool InUse(string home) =>
        File.Exists(Path.Combine(home, AppDbContext.DatabaseName)) || File.Exists(Path.Combine(home, Database)) || File.Exists(Path.Combine(home, "datalocation.txt"));

    public static string DatabaseIn(string folder)
    {
        string now = Path.Combine(folder, AppDbContext.DatabaseName), old = Path.Combine(folder, Database);
        return !File.Exists(now) && File.Exists(old) ? old : now;
    }

    /// <summary>There is still data to rename.</summary>
    public static bool Pending(string appData, string dataFolder) =>
        HomeFolder(appData) == Path.Combine(appData, Id) || Path.GetFileName(DatabaseIn(dataFolder)) == Database;

    /// <summary>Renames the user's folder. Before anything has the database open. False: it couldn't be done, and nothing has changed.</summary>
    public static bool MoveHome(string appData, Action<string> log)
    {
        string old = Path.Combine(appData, Id), now = Path.Combine(appData, NewId);
        try
        {
            if (InUse(old) && !InUse(now))
            {
                if (Directory.Exists(now))
                {
                    // Something else made it. Empty: in the way. Not empty: set aside, so nothing in it is lost.
                    if (Directory.GetFileSystemEntries(now).Length == 0) Directory.Delete(now);
                    else Directory.Move(now, now + "-" + DateTime.Now.ToString("yyyyMMddHHmmss"));
                }
                Directory.Move(old, now);
                log("Data folder renamed");
            }
            // Settings that point into the renamed folder.
            foreach (var name in new[] { "datalocation.txt", "backupfolder.txt" })
            {
                var file = Path.Combine(now, name);
                if (!File.Exists(file)) continue;
                var path = File.ReadAllText(file).Trim();
                if (!(path + "\\").Replace('/', '\\').StartsWith(old.Replace('/', '\\') + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                var moved = now + path[old.Length..];
                if (!Directory.Exists(path) && Directory.Exists(moved)) File.WriteAllText(file, moved);
            }
            return !InUse(old);
        }
        catch (Exception ex) { log("The data folder keeps its previous name for now: " + ex.Message); return false; }
    }

    /// <summary>Renames the database in a data folder. False: it couldn't be done, and nothing has changed.</summary>
    public static bool RenameDatabase(string folder, Action<string> log)
    {
        string now = Path.Combine(folder, AppDbContext.DatabaseName), old = Path.Combine(folder, Database);
        try
        {
            if (!File.Exists(old) || File.Exists(now)) return !File.Exists(old);
            // After a crash or power cut, changes may still be in a side file that belongs to it by name. Opening it settles that.
            using (var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={old};Default Timeout=10;Pooling=False"))
            {
                c.Open();
                using var cmd = c.CreateCommand();
                cmd.CommandText = "PRAGMA journal_mode=DELETE; SELECT COUNT(*) FROM sqlite_master;";
                cmd.ExecuteScalar();
            }
            foreach (var side in new[] { "-journal", "-wal" })
                if (new FileInfo(old + side) is { Exists: true, Length: > 0 }) { log("The database keeps its previous name for now: it is in use"); return false; }
            File.Move(old, now);
            foreach (var side in new[] { "-journal", "-wal", "-shm" })
                try { File.Delete(old + side); } catch { }
            log("Database renamed");
            return true;
        }
        catch (Exception ex) { log("The database keeps its previous name for now: " + ex.Message); return false; }
    }
}
