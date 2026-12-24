using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using HandyPaperForces.Data;
using Microsoft.Data.Sqlite;

namespace HandyPaperForces.Services;

/// <summary>Zips the database and files folder into a dated backup, once per day automatically,
/// or on demand via BackupNow(). Backups older than 30 days are pruned.</summary>
public static class BackupService
{
    /// <summary>Backups are kept away from the live data (a different folder tree), so whatever
    /// happens to the data folder or its drive doesn't take the backups with it. Default:
    /// Documents\Mettle Shop Manager Backups on this PC.</summary>
    public static string DefaultBackupsFolder => AppConfig.TestRoot is string t ? Path.Combine(t, "backups")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mettle Shop Manager Backups");

    public static string BackupsFolder
    {
        get
        {
            var folder = AppConfig.GetBackupFolder() ?? DefaultBackupsFolder;
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    /// <summary>True when a folder is the data folder or inside it (not allowed for backups).</summary>
    public static bool IsInsideDataFolder(string folder)
    {
        try
        {
            var data = Path.GetFullPath(AppDbContext.DataFolder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            var f = Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return f.StartsWith(data, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    /// <summary>Earlier versions kept backups in &lt;data folder&gt;\backups, next to the live files. They are
    /// moved (never deleted) to the backups folder once. Returns how many were moved.</summary>
    public static int MoveOldBackupsOutOfDataFolder()
    {
        var old = Path.Combine(AppDbContext.DataFolder, "backups");
        if (!Directory.Exists(old) || IsInsideDataFolder(BackupsFolder)) return 0;
        int moved = 0;
        foreach (var f in Directory.GetFiles(old))
        {
            try
            {
                var dest = Path.Combine(BackupsFolder, Path.GetFileName(f));
                if (File.Exists(dest))
                {
                    if (Path.GetFileName(f) == "last-backup.txt") { File.Delete(f); continue; }
                    dest = Path.Combine(BackupsFolder, Path.GetFileNameWithoutExtension(f) + "-moved" + Path.GetExtension(f));
                }
                File.Move(f, dest);
                moved++;
            }
            catch { /* leave it where it is */ }
        }
        try { if (!Directory.EnumerateFileSystemEntries(old).Any()) Directory.Delete(old); } catch { }
        return moved;
    }

    private static string MarkerFile => Path.Combine(BackupsFolder, "last-backup.txt");

    public static DateTime? GetLastBackupDate()
    {
        try
        {
            if (File.Exists(MarkerFile))
                return DateTime.Parse(File.ReadAllText(MarkerFile));
        }
        catch { /* ignore -- treat as no backup recorded */ }
        return null;
    }

    public static void RunDailyBackupIfNeeded()
    {
        var last = GetLastBackupDate();
        if (last?.Date == DateTime.Today) return;
        BackupNow();
    }

    /// <param name="label">Optional tag added to the file name, e.g. "before-v0.22.0".</param>
    public static string BackupNow(string? label = null)
    {
        var folder = BackupsFolder;
        var tag = string.IsNullOrWhiteSpace(label) ? "" : "-" + label.Trim();
        var fileName = $"backup-{DateTime.Now:yyyy-MM-dd_HHmmss}{tag}.zip";
        var path = Path.Combine(folder, fileName);
        // Two backups in the same second (e.g. "Back up now" then a restore's safety backup)
        // must not collide -- and must never overwrite or delete an existing backup.
        for (int n = 2; File.Exists(path); n++)
            path = Path.Combine(folder, $"backup-{DateTime.Now:yyyy-MM-dd_HHmmss}{tag}-{n}.zip");

        // The live database can't be zipped directly: on Windows the open connection pool holds
        // it with write access (copying it fails with "being used by another process"), and in
        // WAL mode the newest changes are still in the -wal file. SQLite's backup API takes a
        // complete, consistent copy while the program keeps running.
        var snapshot = File.Exists(AppDbContext.DbPath) ? SnapshotDatabase() : null;
        try
        {
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            if (snapshot != null)
                zip.CreateEntryFromFile(snapshot, "handypaperforces.db");

            if (Directory.Exists(AppDbContext.FilesFolder))
                foreach (var file in Directory.GetFiles(AppDbContext.FilesFolder, "*", SearchOption.AllDirectories))
                {
                    var rel = "files/" + Path.GetRelativePath(AppDbContext.FilesFolder, file).Replace('\\', '/');
                    zip.CreateEntryFromFile(file, rel);
                }
        }
        }
        catch
        {
            try { File.Delete(path); } catch { }   // don't leave a half-written backup in the list
            throw;
        }
        finally
        {
            if (snapshot != null) try { File.Delete(snapshot); } catch { }
        }

        SafeFile.WriteText(MarkerFile, DateTime.Now.ToString("o"), bom: false);

        // Prune backups older than 30 days.
        foreach (var f in Directory.GetFiles(folder, "backup-*.zip"))
        {
            try
            {
                if (File.GetCreationTime(f) < DateTime.Now.AddDays(-30))
                    File.Delete(f);
            }
            catch { /* best-effort cleanup */ }
        }

        return path;
    }

    /// <summary>Writes a consistent copy of the live database to a temporary file (SQLite online
    /// backup, so it includes changes still in the WAL and works while the file is open).
    /// The caller deletes the returned file.</summary>
    public static string SnapshotDatabase()
    {
        var temp = Path.Combine(Path.GetTempPath(), "hpf-snapshot-" + Guid.NewGuid().ToString("N") + ".db");
        using (var src = new SqliteConnection($"Data Source={AppDbContext.DbPath};Pooling=False"))
        using (var dst = new SqliteConnection($"Data Source={temp};Pooling=False"))
        {
            src.Open();
            dst.Open();
            // Another PC (or this one) may be saving at this moment; in the shared-folder-safe journal
            // mode the copy has to wait its turn. Wait up to ~30 seconds instead of failing.
            using (var bt = src.CreateCommand()) { bt.CommandText = "PRAGMA busy_timeout = 5000;"; bt.ExecuteNonQuery(); }
            for (int attempt = 0; ; attempt++)
            {
                try { src.BackupDatabase(dst); break; }
                catch (SqliteException ex) when ((ex.SqliteErrorCode == 5 || ex.SqliteErrorCode == 6) && attempt < 60)
                {
                    System.Threading.Thread.Sleep(500);
                }
            }
            // Leave a plain single-file database (no -wal side file needed to read it).
            using var cmd = dst.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode = DELETE;";
            cmd.ExecuteNonQuery();
        }
        return temp;
    }
}
