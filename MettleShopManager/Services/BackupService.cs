using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using MettleShopManager.Data;
using Microsoft.Data.Sqlite;

namespace MettleShopManager.Services;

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

    // ---- Shared data: one PC makes the daily backup ----
    /// <summary>True when this PC uses a data folder other than its own AppData one (normally a shared folder).</summary>
    public static bool IsSharedData => AppConfig.GetConfiguredDataRoot() != null;

    /// <summary>The PC chosen to back up shared data ("OFFICE-PC\ryan"), or "" when none is yet.</summary>
    public static string BackupPc => ReadCompany("BackupPc") ?? "";

    /// <summary>Does this PC make the daily backup? Always for its own data; for shared data only if it is the chosen one.</summary>
    public static bool IsBackupPc => !IsSharedData || BackupPc.Equals(AppDbContext.ThisPc, StringComparison.OrdinalIgnoreCase);

    public static void UseThisPc()
    {
        using var db = new AppDbContext();
        var co = db.Companies.FirstOrDefault() ?? throw new InvalidOperationException("Company information is missing.");
        co.BackupPc = AppDbContext.ThisPc;
        db.SaveChanges();
        AppDbContext.LogActivity(AppDbContext.CurrentUserName, $"Daily backups are now made by {AppDbContext.ThisPc}");
    }

    /// <summary>Makes this PC the backup PC if shared data has none yet. True when it did.</summary>
    public static bool ClaimIfUnassigned()
    {
        if (!IsSharedData || BackupPc != "") return false;
        UseThisPc();
        return true;
    }

    /// <summary>A message when the chosen PC hasn't backed up shared data for over three days, or null.</summary>
    public static string? StaleBackupWarning(DateTime? now = null)
    {
        if (!IsSharedData || IsBackupPc) return null;
        var last = LastAutoBackup;
        if (last is DateTime d && (now ?? DateTime.Now) - d < TimeSpan.FromDays(3)) return null;
        return $"Your shared data hasn't been backed up since {(last is DateTime l ? l.ToString("d") : "daily backups moved to one PC")}.\n\n" +
               $"Backups are made by {BackupPc} when the program is opened there. Open it on that PC, or choose another in Settings > Data & backups.";
    }

    private static DateTime? LastAutoBackup =>
        DateTime.TryParse(ReadCompany("LastAutoBackupAt"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) ? d : null;

    /// <summary>The key made from the backup password, or null when backups aren't protected.</summary>
    public static BackupCrypto.Key? SavedKey => BackupCrypto.Key.Parse(ReadCompany("BackupKey"));

    /// <summary>Protects new backups with a password (null = stop). Backups already made don't change.</summary>
    public static void SetPassword(string? password)
    {
        using var db = new AppDbContext();
        var co = db.Companies.FirstOrDefault() ?? throw new InvalidOperationException("Company information is missing.");
        co.BackupKey = password == null ? "" : BackupCrypto.Key.FromPassword(password).ToString();
        db.SaveChanges();
    }

    // Read directly, because this is also needed before the database is upgraded (when the column may not exist yet).
    private static string? ReadCompany(string column)
    {
        if (!File.Exists(AppDbContext.DbPath)) return null;
        try
        {
            using var conn = new SqliteConnection($"Data Source={AppDbContext.DbPath};Pooling=False;Default Timeout=30");
            conn.Open();
            using var has = conn.CreateCommand();
            has.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Companies') WHERE name = $c";
            has.Parameters.AddWithValue("$c", column);
            if (Convert.ToInt32(has.ExecuteScalar()) == 0) return null;
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT \"{column}\" FROM Companies ORDER BY Id LIMIT 1";
            return cmd.ExecuteScalar() as string;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 11 or 26) { return null; } // damaged: the start-up check reports it
    }

    /// <summary>Where the backup before a database upgrade goes. On a shared-data PC that isn't the backup PC it
    /// stays in the shared folder (the backup PC collects it), so no copy is left in that person's Documents.</summary>
    public static string PreUpgradeFolder => IsBackupPc ? BackupsFolder : DataFolderBackups;
    private static string DataFolderBackups => Path.Combine(AppDbContext.DataFolder, "backups");

    /// <summary>Every backup file, plain or protected, in the backups folder and waiting in the data folder.</summary>
    public static System.Collections.Generic.IEnumerable<string> AllBackups() =>
        new[] { BackupsFolder, DataFolderBackups }.Distinct().Where(Directory.Exists).SelectMany(BackupsIn);

    private static System.Collections.Generic.IEnumerable<string> BackupsIn(string folder) =>
        Directory.GetFiles(folder, "backup-*").Where(f => Path.GetExtension(f).ToLowerInvariant() is ".zip" or BackupCrypto.Extension);

    public static void RunDailyBackupIfNeeded()
    {
        if (!IsBackupPc)
        {
            // Copies this PC made before one PC took over age out as usual, but only while that PC is backing up.
            if (LastAutoBackup is DateTime d && DateTime.Now - d < TimeSpan.FromDays(7)) Prune(BackupsFolder);
            return;
        }
        var last = GetLastBackupDate();
        if (last?.Date == DateTime.Today) return;
        BackupNow();
    }

    /// <param name="label">Optional tag added to the file name, e.g. "before-v0.22.0".</param>
    public static string BackupNow(string? label = null, string? intoFolder = null)
    {
        var folder = intoFolder ?? BackupsFolder;
        Directory.CreateDirectory(folder);
        var key = SavedKey;
        var ext = key == null ? ".zip" : BackupCrypto.Extension;
        var tag = string.IsNullOrWhiteSpace(label) ? "" : "-" + label.Trim();
        var fileName = $"backup-{DateTime.Now:yyyy-MM-dd_HHmmss}{tag}{ext}";
        var path = Path.Combine(folder, fileName);
        // Two backups in the same second (e.g. "Back up now" then a restore's safety backup)
        // must not collide -- and must never overwrite or delete an existing backup.
        for (int n = 2; File.Exists(path); n++)
            path = Path.Combine(folder, $"backup-{DateTime.Now:yyyy-MM-dd_HHmmss}{tag}-{n}{ext}");

        // The live database can't be zipped directly: on Windows the open connection pool holds
        // it with write access (copying it fails with "being used by another process"), and in
        // WAL mode the newest changes are still in the -wal file. SQLite's backup API takes a
        // complete, consistent copy while the program keeps running.
        var snapshot = File.Exists(AppDbContext.DbPath) ? SnapshotDatabase() : null;
        try
        {
        using (Stream target = new FileStream(path, FileMode.CreateNew))
        using (Stream output = key == null ? target : BackupCrypto.Encrypt(target, key))
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create))
        {
            if (snapshot != null)
                zip.CreateEntryFromFile(snapshot, AppDbContext.DatabaseName);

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

        if (intoFolder != null && intoFolder != BackupsFolder) return path;
        SafeFile.WriteText(MarkerFile, DateTime.Now.ToString("o"), bom: false);
        if (IsSharedData && IsBackupPc)
        {
            try
            {
                using var db = new AppDbContext { SuppressTracking = true };
                if (db.Companies.FirstOrDefault() is { } co) { co.LastAutoBackupAt = DateTime.Now; db.SaveChanges(); }
            }
            catch { /* the backup itself is fine; the next one records the time */ }
        }
        Prune(folder);
        return path;
    }

    /// <summary>Removes backups older than 30 days.</summary>
    private static void Prune(string folder)
    {
        foreach (var f in BackupsIn(folder))
        {
            try
            {
                if (File.GetCreationTime(f) < DateTime.Now.AddDays(-30))
                    File.Delete(f);
            }
            catch { /* best-effort cleanup */ }
        }
    }

    /// <summary>Writes a consistent copy of the live database to a temporary file (SQLite online
    /// backup, so it includes changes still in the WAL and works while the file is open).
    /// The caller deletes the returned file.</summary>
    public static string SnapshotDatabase()
    {
        var temp = Path.Combine(Path.GetTempPath(), "msm-snapshot-" + Guid.NewGuid().ToString("N") + ".db");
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
