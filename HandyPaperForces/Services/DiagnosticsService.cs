using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using HandyPaperForces.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace HandyPaperForces.Services;

/// <summary>The old Help menu: Export diagnostics, Open logs folder and About.</summary>
public static class DiagnosticsService
{
    public static string LogFile => Path.Combine(AppDbContext.DataFolder, "error-log.txt");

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
        var dlg = new SaveFileDialog { Title = "Export diagnostics", FileName = "handy-paper-forces-diagnostics.txt", Filter = "Text file (*.txt)|*.txt" };
        if (dlg.ShowDialog(owner) != true) return;
        SafeFile.WriteText(dlg.FileName, Build());
        MessageBox.Show(owner!, $"Saved to {dlg.FileName}.\n\nSend this file along when you report a problem.", "Export diagnostics",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public static void OpenLogsFolder()
    {
        var dir = AppDbContext.DataFolder;
        Directory.CreateDirectory(dir);
        if (File.Exists(LogFile)) HandyPaperForces.Services.Shell.Open("explorer.exe", $"/select,\"{LogFile}\"");
        else HandyPaperForces.Services.Shell.Open(dir);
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
