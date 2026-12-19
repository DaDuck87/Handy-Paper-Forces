using System;
using System.IO;
using System.IO.Compression;
using HandyPaperForces.Data;

namespace HandyPaperForces.Services;

/// <summary>Zips the database and files folder into a dated backup, once per day automatically,
/// or on demand via BackupNow(). Backups older than 30 days are pruned.</summary>
public static class BackupService
{
    public static string BackupsFolder
    {
        get
        {
            var folder = Path.Combine(AppDbContext.DataFolder, "backups");
            Directory.CreateDirectory(folder);
            return folder;
        }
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

    public static string BackupNow()
    {
        var folder = BackupsFolder;
        var fileName = $"backup-{DateTime.Now:yyyy-MM-dd_HHmmss}.zip";
        var path = Path.Combine(folder, fileName);

        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            if (File.Exists(AppDbContext.DbPath))
                zip.CreateEntryFromFile(AppDbContext.DbPath, "handypaperforces.db");

            if (Directory.Exists(AppDbContext.FilesFolder))
                foreach (var file in Directory.GetFiles(AppDbContext.FilesFolder, "*", SearchOption.AllDirectories))
                {
                    var rel = "files/" + Path.GetRelativePath(AppDbContext.FilesFolder, file).Replace('\\', '/');
                    zip.CreateEntryFromFile(file, rel);
                }
        }

        File.WriteAllText(MarkerFile, DateTime.Now.ToString("o"));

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
}
