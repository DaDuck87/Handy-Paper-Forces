using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using MettleShopManager.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace MettleShopManager.Services;

/// <summary>The old Help menu: Export diagnostics, Open logs folder and About.</summary>
public static class DiagnosticsService
{
    public static string LogFile => Path.Combine(AppDbContext.DataFolder, "error-log.txt");

    /// <summary>How long each step of the last start took.</summary>
    public static string StartupTimesFile => Path.Combine(AppDbContext.DataFolder, "startup-times.txt");

    public static string Build() => ErrorLog.Scrub(BuildRaw());

    private static string BuildRaw()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Mettle Shop Manager v{UpdateService.CurrentVersion}");
        sb.AppendLine($".NET {Environment.Version} / {RuntimeInformation.OSDescription} {RuntimeInformation.OSArchitecture}");
        sb.AppendLine($"Data folder: {AppDbContext.DataFolder}");
        sb.AppendLine($"Backup folder: {BackupService.BackupsFolder}");
        try { sb.AppendLine($"Backups: {Directory.GetFiles(BackupService.BackupsFolder, "*.zip").Length}"); } catch { sb.AppendLine("Backups: (unreadable)"); }
        sb.AppendLine();
        sb.AppendLine("Records:");
        try
        {
            using var db = new AppDbContext();
            foreach (var p in typeof(AppDbContext).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                         .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
                         .OrderBy(p => p.Name))
            {
                try
                {
                    var set = (IQueryable<object>)p.GetValue(db)!;
                    sb.AppendLine($"  {p.Name}: {set.Count()}");
                }
                catch { sb.AppendLine($"  {p.Name}: ?"); }
            }
        }
        catch (Exception ex) { sb.AppendLine("  (could not open the database: " + ex.Message + ")"); }
        sb.AppendLine();
        sb.AppendLine("Last update:");
        try { sb.AppendLine(File.Exists(UpdateService.UpdateLogFile) ? File.ReadAllText(UpdateService.UpdateLogFile) : "(no update log yet)"); }
        catch { sb.AppendLine("(update log unreadable)"); }
        sb.AppendLine("Last start:");
        try { sb.AppendLine(File.Exists(StartupTimesFile) ? File.ReadAllText(StartupTimesFile) : "(no times yet)"); }
        catch { sb.AppendLine("(start-up times unreadable)"); }
        sb.AppendLine("Recent log:");
        try
        {
            sb.AppendLine(File.Exists(LogFile) ? string.Join(Environment.NewLine, File.ReadAllLines(LogFile).TakeLast(200)) : "(no log yet)");
            sb.AppendLine("(names, emails, paths, keys and long numbers are hidden in this file)");
        }
        catch { sb.AppendLine("(log unreadable)"); }
        return sb.ToString();
    }

    public static void Export(Window? owner)
    {
        // Without a folder, Windows opens the one last used in this program, which is often the backup folder.
        var dlg = new SaveFileDialog
        {
            Title = "Export diagnostics", FileName = "mettle-shop-manager-diagnostics.txt", Filter = "Text file (*.txt)|*.txt",
            InitialDirectory = DownloadsFolder(),
        };
        if (dlg.ShowDialog(owner) != true) return;
        SafeFile.WriteText(dlg.FileName, Build());
        MessageBox.Show(owner!, $"Saved to {dlg.FileName}.\n\nSend this file along when you report a problem.", "Export diagnostics",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>The Downloads folder, also when it was moved; the Desktop if there is none.</summary>
    private static string DownloadsFolder()
    {
        try
        {
            if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out var p) == 0 && Directory.Exists(p)) return p;
        }
        catch { }
        return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token,
        [MarshalAs(UnmanagedType.LPWStr)] out string path);

    public static void OpenLogsFolder()
    {
        var dir = AppDbContext.DataFolder;
        Directory.CreateDirectory(dir);
        if (File.Exists(LogFile)) MettleShopManager.Services.Shell.Open("explorer.exe", $"/select,\"{LogFile}\"");
        else MettleShopManager.Services.Shell.Open(dir);
    }

    public static void About(Window? owner)
    {
        var r = MessageBox.Show(owner!,
            $"Mettle Shop Manager\nVersion {UpdateService.CurrentVersion}\n\nData folder: {AppDbContext.DataFolder}\nBackup folder: {BackupService.BackupsFolder}\n\n" +
            "Export a diagnostics file for troubleshooting now?",
            "About Mettle Shop Manager", MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (r == MessageBoxResult.Yes) Export(owner);
    }
}
