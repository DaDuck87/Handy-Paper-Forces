using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MettleShopManager.Data;
using Microsoft.Win32;

namespace MettleShopManager.Services;

/// <summary>
/// The Windows side of PreviousName: an update installed by a version with the previous name still opens the program under
/// that name. That first start opens the data where it is and confirms the update; then the program opens itself
/// again under its new name, and that start renames the folders and database and tidies up. Remove with PreviousName.
/// </summary>
public static class NameChangeService
{
    public const string AfterArgument = "--renamed-from";

    private static string AppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    private static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static string InstallDir => AppContext.BaseDirectory.TrimEnd('\\', '/');

    /// <summary>This start is by the update helper of a version with the previous name.</summary>
    public static bool StartedUnderPreviousName =>
        string.Equals(Path.GetFileName(Environment.ProcessPath), PreviousName.ExeName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Where the updater keeps its notes: the helper that is waiting for this start looks in the folder it knows.</summary>
    public static string UpdaterHome => Path.Combine(LocalAppData, StartedUnderPreviousName ? PreviousName.Id : PreviousName.NewId);

    /// <summary>Makes a backup before any data is renamed (once a day at most, should renaming have to wait).
    /// False: it failed, so nothing may be renamed now.</summary>
    public static bool BackUpFirst()
    {
        const string label = "before-rename";
        try
        {
            if (!PreviousName.Pending(AppData, AppDbContext.DataFolder)) return true;
            var folder = BackupService.PreUpgradeFolder;
            if (Directory.Exists(folder) && Directory.GetFiles(folder, $"backup-*-{label}*").Any(f => File.GetLastWriteTime(f) > DateTime.Now.AddDays(-1))) return true;
            UpdateService.Note("Backup made: " + Path.GetFileName(BackupService.BackupNow(label, folder)));
            return true;
        }
        catch (Exception ex) { UpdateService.Note("No backup could be made, so nothing is renamed yet: " + ex.Message); return false; }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); }
    }

    /// <summary>Opens the program under its new name; the caller then closes this copy. False: carry on under this one.</summary>
    public static bool ReopenUnderNewName()
    {
        if (!StartedUnderPreviousName) return false;
        try
        {
            var exe = Path.Combine(InstallDir, PreviousName.NewExeName);
            if (!File.Exists(exe)) return false;
            var psi = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = InstallDir };
            psi.ArgumentList.Add(AfterArgument);
            psi.ArgumentList.Add(Environment.ProcessId.ToString());
            return Process.Start(psi) != null;
        }
        catch (Exception ex) { UpdateService.Note("Couldn't open under the new name: " + ex.Message); return false; }
    }

    /// <summary>Before anything opens the data. True when this start follows ReopenUnderNewName.</summary>
    public static bool CarryOver(string[] args)
    {
        if (StartedUnderPreviousName) return false;
        var at = Array.IndexOf(args, AfterArgument);
        if (at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out var pid))
            try { using var p = Process.GetProcessById(pid); p.WaitForExit(30000); } catch { /* closed already */ }

        // The update's log comes along; the rest of that folder is only of use to the helper.
        try
        {
            var oldLog = Path.Combine(LocalAppData, PreviousName.Id, "updater", "update-log.txt");
            if (File.Exists(oldLog) && !File.Exists(UpdateService.UpdateLogFile))
            {
                File.Copy(oldLog, UpdateService.UpdateLogFile);
                UpdateService.MarkOpened(); // or this would look like an update that is still being finished
            }
        }
        catch { }

        // After ReopenUnderNewName the backup has just been made.
        if (at < 0 && !BackUpFirst()) return false;
        PreviousName.MoveHome(AppData, UpdateService.Note);
        PreviousName.RenameDatabase(AppDbContext.DataFolder, UpdateService.Note);
        return at >= 0;
    }

    /// <summary>Once the program has opened its data: shortcuts, the entry in Windows' list of apps, and leftover files.
    /// Every step is tried again at the next start until there is nothing left to do.</summary>
    public static void TidyUp()
    {
        if (StartedUnderPreviousName) return;
        var oldExe = Path.Combine(InstallDir, PreviousName.ExeName);
        try
        {
            if (PreviousName.ProgramFiles.Any(f => File.Exists(Path.Combine(InstallDir, f))))
            {
                // Shortcuts first: the previous program file only goes once nothing points at it any more.
                if (!RepointShortcuts(oldExe, Path.Combine(InstallDir, PreviousName.NewExeName))) return;
                foreach (var f in PreviousName.ProgramFiles) File.Delete(Path.Combine(InstallDir, f));
                UpdateService.Note("Program files with the previous name removed");
            }
        }
        catch (Exception ex) { UpdateService.Note("Some files with the previous name are still there: " + ex.Message); }
        try { RenameUninstallEntry(); } catch (Exception ex) { UpdateService.Note("List of apps: " + ex.Message); }
        try
        {
            // The update helper reads its notes here for up to 5 minutes after the start, so leave them until later.
            var old = Path.Combine(LocalAppData, PreviousName.Id);
            var confirmed = Path.Combine(old, "updater", "started-ok.txt");
            if (Directory.Exists(old) && (!File.Exists(confirmed) || File.GetLastWriteTimeUtc(confirmed) < DateTime.UtcNow.AddMinutes(-10)))
            {
                // The version before the update looks for the data under the previous name, so it can't be gone back to by hand.
                var before = Path.Combine(InstallDir, "previous-version");
                if (File.Exists(Path.Combine(before, PreviousName.ExeName))) Directory.Delete(before, true);
                foreach (var d in Directory.GetDirectories(Path.GetTempPath(), PreviousName.Id + "_Update_*")) Directory.Delete(d, true); // downloads
                Directory.Delete(old, true);
            }
        }
        catch { }
    }

    /// <summary>Points every shortcut to the previous program file (desktop, Start menu, taskbar) at the new one. False if one couldn't be changed.</summary>
    private static bool RepointShortcuts(string oldExe, string newExe)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell");
        if (type == null) return false;
        dynamic shell = Activator.CreateInstance(type)!;
        var all = true;
        foreach (var file in Shortcuts())
            try
            {
                dynamic link = shell.CreateShortcut(file);
                if (!string.Equals((string)link.TargetPath, oldExe, StringComparison.OrdinalIgnoreCase)) continue;
                link.TargetPath = newExe;
                if (((string)link.IconLocation).Contains(PreviousName.ExeName, StringComparison.OrdinalIgnoreCase)) link.IconLocation = newExe + ",0";
                link.Save();
                var name = Path.GetFileNameWithoutExtension(file);
                if (name.Contains(PreviousName.ShortcutName, StringComparison.OrdinalIgnoreCase) || name.Contains(PreviousName.Id, StringComparison.OrdinalIgnoreCase))
                {
                    var better = Path.Combine(Path.GetDirectoryName(file)!, "Mettle Shop Manager.lnk");
                    if (!File.Exists(better)) File.Move(file, better);
                    else File.Delete(file); // the shortcut with the new name is right next to it
                }
                UpdateService.Note("Shortcut updated: " + Path.GetFileName(file));
            }
            catch (Exception ex) { all = false; UpdateService.Note($"Shortcut {Path.GetFileName(file)} couldn't be updated: {ex.Message}"); }
        return all;
    }

    private static IEnumerable<string> Shortcuts()
    {
        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true };
        var folders = new[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), false),
            (Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), true),
            (Path.Combine(AppData, "Microsoft", "Internet Explorer", "Quick Launch"), true),
        };
        foreach (var (folder, deep) in folders)
            if (folder != "" && Directory.Exists(folder))
                foreach (var f in Directory.GetFiles(folder, "*.lnk", deep ? options : new EnumerationOptions { IgnoreInaccessible = true })) yield return f;
    }

    private static void RenameUninstallEntry()
    {
        const string list = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";
        using (var old = Registry.CurrentUser.OpenSubKey(list + PreviousName.Id))
        {
            if (old == null) return;
            using var now = Registry.CurrentUser.CreateSubKey(list + PreviousName.NewId);
            foreach (var name in old.GetValueNames()) now.SetValue(name, old.GetValue(name)!, old.GetValueKind(name));
        }
        Registry.CurrentUser.DeleteSubKeyTree(list + PreviousName.Id);
        UpdateService.Note("Entry in Windows' list of apps renamed");
    }
}
