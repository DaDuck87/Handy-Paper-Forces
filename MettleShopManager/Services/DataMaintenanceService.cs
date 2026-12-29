using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

/// <summary>Restore-from-backup, delete-database and app restart.</summary>
public static class DataMaintenanceService
{
    public class BackupFile
    {
        public string Path { get; set; } = "";
        public string Name => System.IO.Path.GetFileName(Path);
        public DateTime Saved { get; set; }
        public long SizeKb { get; set; }
    }

    public static List<BackupFile> ListBackups()
    {
        try
        {
            return BackupService.AllBackups()
                .Select(f => new FileInfo(f))
                .OrderByDescending(f => f.LastWriteTime)
                .Select(f => new BackupFile { Path = f.FullName, Saved = f.LastWriteTime, SizeKb = Math.Max(1, f.Length / 1024) })
                .ToList();
        }
        catch { return new List<BackupFile>(); }
    }

    /// <summary>
    /// Replaces all records and attached files with the contents of a backup zip. User accounts
    /// on this computer are kept (so nobody is locked out by restoring an older copy). A safety
    /// backup of the current data is taken first. The app must restart afterwards.
    /// </summary>
    public static string PendingRestorePath => Path.Combine(AppDbContext.DataFolder, "pending-restore.zip");

    /// <summary>
    /// The database can't be swapped while the program has it open (Windows locks the file), so a
    /// restore is staged: the backup is checked and copied next to the database, and the swap happens
    /// at the next start, before anything opens the database. The caller restarts the app.
    /// </summary>
    public static void RestoreBackup(string zipPath, string? password = null) =>
        StageRestore(zipPath, password, () => BackupService.BackupNow());

    /// <summary>Checks a backup (opening it first if it is protected) and puts it next to the database for the next start.</summary>
    public static void StageRestore(string backupPath, string? password = null, Action? beforeStaging = null)
    {
        var ready = PendingRestorePath + ".part";
        try
        {
            if (BackupCrypto.IsEncrypted(backupPath)) BackupCrypto.Decrypt(backupPath, ready, BackupService.SavedKey, password);
            else File.Copy(backupPath, ready, overwrite: true);
            using (var z = ZipFile.OpenRead(ready))
                if (!z.Entries.Any(e => e.FullName.Equals("mettleshopmanager.db", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("That file doesn't contain a Mettle Shop Manager database.");
            beforeStaging?.Invoke();
            File.Move(ready, PendingRestorePath, overwrite: true);
        }
        finally { try { if (File.Exists(ready)) File.Delete(ready); } catch { } }
    }

    /// <summary>Called first thing at startup: finishes a staged restore. Returns a message to show, or null.</summary>
    public static string? ApplyPendingRestore()
    {
        if (!File.Exists(PendingRestorePath)) return null;
        try
        {
            ApplyRestore(PendingRestorePath);
            return "Backup restored.";
        }
        catch (Exception ex)
        {
            return "The backup could not be restored, so your data was left as it was:\n" + ex.Message;
        }
        finally
        {
            try { File.Delete(PendingRestorePath); } catch { }
        }
    }

    private static void ApplyRestore(string zipPath)
    {
        // 1. Remember current user accounts (bring this database up to date first, so reading
        //    the Users table can't fail on a column a newer version added).
        List<User> users;
        Company? current;
        using (var db = new AppDbContext())
        {
            try { db.Database.Migrate(); } catch { /* read what is there */ }
            users = db.Users.AsNoTracking().ToList();
            current = db.Companies.AsNoTracking().FirstOrDefault();
        }

        // 2. Unpack to a temp folder and check it's really one of our backups.
        var temp = Path.Combine(Path.GetTempPath(), "msm-restore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        var rollbackDb = AppDbContext.DbPath + ".before-restore";
        var filesDst = AppDbContext.FilesFolder;
        var rollbackFiles = filesDst.TrimEnd('\\', '/') + "-before-restore";
        bool swapped = false;
        try
        {
            ZipFile.ExtractToDirectory(zipPath, temp);
            var dbFile = Path.Combine(temp, "mettleshopmanager.db");
            if (!File.Exists(dbFile))
                throw new InvalidOperationException("That file doesn't contain a Mettle Shop Manager database.");

            // 3. Close pooled connections (the last close checkpoints the WAL into the .db file)
            //    and set the current database and files aside, so a failure below can put them back.
            SqliteConnection.ClearAllPools();
            foreach (var ext in new[] { "-wal", "-shm" })
                for (int attempt = 0; File.Exists(AppDbContext.DbPath + ext); attempt++)
                {
                    try { File.Delete(AppDbContext.DbPath + ext); }
                    catch (IOException) when (attempt < 40) { System.Threading.Thread.Sleep(250); }
                }
            // The previous copy of the program may still be closing; wait for it to let go of the file.
            for (int attempt = 0; ; attempt++)
            {
                try { File.Copy(AppDbContext.DbPath, rollbackDb, overwrite: true); break; }
                catch (IOException) when (attempt < 40) { System.Threading.Thread.Sleep(250); }
            }
            if (Directory.Exists(rollbackFiles)) Directory.Delete(rollbackFiles, true);
            Directory.Move(filesDst, rollbackFiles);
            Directory.CreateDirectory(filesDst);
            swapped = true;

            // 4. Swap the database file in.
            for (int attempt = 0; ; attempt++)
            {
                try { File.Copy(dbFile, AppDbContext.DbPath, overwrite: true); break; }
                catch (IOException) when (attempt < 40) { System.Threading.Thread.Sleep(250); }
            }

            // 5. Swap attached files in.
            var filesSrc = Path.Combine(temp, "files");
            if (Directory.Exists(filesSrc))
                foreach (var f in Directory.GetFiles(filesSrc, "*", SearchOption.AllDirectories))
                {
                    var dest = Path.Combine(filesDst, Path.GetRelativePath(filesSrc, f));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Copy(f, dest, true);
                }

            // 6. Bring an older backup up to the current schema, then put the user accounts back.
            using (var db2 = new AppDbContext { SuppressTracking = true })
            {
                db2.Database.Migrate();
                db2.Users.RemoveRange(db2.Users.ToList());
                // Saved sign-ins from the backup's time are not brought back.
                db2.RememberedSignIns.RemoveRange(db2.RememberedSignIns.ToList());
                // Which PC backs up, and the backup password, stay as they are now, not as they were in the backup.
                if (current != null && db2.Companies.FirstOrDefault() is { } co)
                {
                    co.BackupPc = current.BackupPc;
                    co.LastAutoBackupAt = current.LastAutoBackupAt;
                    if (current.BackupKey != "") co.BackupKey = current.BackupKey;
                }
                db2.SaveChanges();
                var employeeIds = db2.Employees.Select(e => e.Id).ToHashSet();
                foreach (var u in users)
                {
                    u.Employee = null;
                    if (u.EmployeeId is int eid && !employeeIds.Contains(eid)) u.EmployeeId = null;
                    db2.Users.Add(u);
                }
                db2.ActivityLog.Add(new ActivityLogEntry { User = AppDbContext.CurrentUserName, Text = $"Restored backup {Path.GetFileName(zipPath)}" });
                db2.SaveChanges();
            }
            SqliteConnection.ClearAllPools();

            // Success: drop the set-aside copies.
            try { File.Delete(rollbackDb); } catch { }
            try { Directory.Delete(rollbackFiles, true); } catch { }
        }
        catch
        {
            if (swapped)
            {
                // Put the data that was there before back exactly as it was.
                SqliteConnection.ClearAllPools();
                foreach (var ext in new[] { "-wal", "-shm" })
                    try { File.Delete(AppDbContext.DbPath + ext); } catch { }
                File.Copy(rollbackDb, AppDbContext.DbPath, overwrite: true);
                try { File.Delete(rollbackDb); } catch { }
                try { Directory.Delete(filesDst, true); } catch { }
                Directory.Move(rollbackFiles, filesDst);
            }
            throw;
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch { }
        }
    }

    /// <summary>Restores a bare database file (.db / .sqlite) by wrapping it like one of our backup zips.</summary>
    public static void RestoreDatabaseFile(string dbPath)
    {
        var temp = Path.Combine(Path.GetTempPath(), "msm-dbwrap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var zip = Path.Combine(temp, "wrapped.zip");
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
                z.CreateEntryFromFile(dbPath, "mettleshopmanager.db");
            RestoreBackup(zip);
        }
        finally { try { Directory.Delete(temp, true); } catch { } }
    }

    /// <summary>
    /// Replaces the current records with a backup from the earlier version of the program (.json).
    /// A backup of the current data is taken first; user accounts are kept.
    /// </summary>
    public static LegacyJsonImporter RestoreLegacyJson(string jsonPath)
    {
        if (!LegacyJsonImporter.LooksLikeLegacy(jsonPath))
            throw new InvalidOperationException("That file isn't a Mettle Shop Manager backup from the earlier version.");
        DeleteDatabase();   // takes a backup first, keeps users and company info
        using (var db = new AppDbContext { SuppressTracking = true })
        {
            db.PriceListItems.RemoveRange(db.PriceListItems.ToList());
            db.SaveChanges();
        }
        var imp = new LegacyJsonImporter();
        // All the imported records go in together: a failure part-way leaves no half-import
        // (and the backup taken just above holds the data from before).
        AppDbContext.Batch(() => imp.Import(jsonPath, AppDbContext.FilesFolder));
        return imp;
    }

    /// <summary>Where the earlier version kept its automatic backups on this computer, if it's there.</summary>
    public static string? LegacyBackupsFolder()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        foreach (var name in new[] { "Mettle Shop Manager", "mettle-shop-manager", "Electron" })
        {
            var b = Path.Combine(appData, name, "backups");
            if (Directory.Exists(b)) return b;
        }
        return null;
    }

    /// <summary>Deletes every business record (invoices, clients, expenses, payroll, projects,
    /// inventory...) and attached files. User accounts, company information, the price list
    /// and the activity log are kept. A backup is taken first.</summary>
    public static void DeleteDatabase()
    {
        BackupService.BackupNow();

        var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Users", "Companies", "PriceListItems", "ActivityLog", "__EFMigrationsHistory", "sqlite_sequence"
        };

        using (var db = new AppDbContext { SuppressTracking = true })
        {
            var conn = db.Database.GetDbConnection();
            conn.Open();
            var tables = new List<string>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
                using var r = cmd.ExecuteReader();
                while (r.Read()) tables.Add(r.GetString(0));
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA foreign_keys = OFF;";
                cmd.ExecuteNonQuery();
            }
            using (var tx = conn.BeginTransaction())
            {
                foreach (var t in tables.Where(t => !keep.Contains(t)))
                {
                    using var cmd = conn.CreateCommand();
                    cmd.Transaction = tx;
                    cmd.CommandText = $"DELETE FROM \"{t.Replace("\"", "\"\"")}\";";
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = "UPDATE Users SET EmployeeId = NULL;";
                    cmd.ExecuteNonQuery();
                }
                // The preloaded system types and estimator components were just deleted with
                // everything else; mark them to be preloaded again (otherwise the System
                // Calculator and time estimates are left with an empty list for good).
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = "UPDATE Companies SET SystemsSeeded = 0;";
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA foreign_keys = ON;";
                cmd.ExecuteNonQuery();
            }
            conn.Close();
        }

        try
        {
            foreach (var f in Directory.GetFiles(AppDbContext.FilesFolder, "*", SearchOption.AllDirectories))
                File.Delete(f);
        }
        catch { /* best-effort */ }

        using (var db2 = new AppDbContext { SuppressTracking = true })
        {
            db2.ActivityLog.Add(new ActivityLogEntry { User = AppDbContext.CurrentUserName, Text = "Deleted the database (users and company information kept)" });
            db2.SaveChanges();
        }
        try { AppDbContext.SeedSystemsIfNeeded(); } catch { /* re-seeded at next start-up otherwise */ }
    }

    public static void RestartApp()
    {
        // Let go of the database before the new copy starts (it may need to swap the file in).
        SqliteConnection.ClearAllPools();
        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
            MettleShopManager.Services.Shell.Open(exe);
        AppLifetime.Shutdown();
    }
}
