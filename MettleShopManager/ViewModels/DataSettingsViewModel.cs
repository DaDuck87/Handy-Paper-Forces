using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using MettleShopManager.Models;
using System.IO.Compression;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Services;
using Microsoft.Win32;

namespace MettleShopManager.ViewModels;

public class DataSettingsViewModel : ViewModelBase
{
    private string _currentFolder = AppDbContext.DataFolder;
    public string CurrentFolder { get => _currentFolder; set => Set(ref _currentFolder, value); }

    public string LastBackupText
    {
        get
        {
            var last = BackupService.GetLastBackupDate();
            return last == null ? "No backup yet" : $"Last backup: {last:g}";
        }
    }

    public RelayCommand ChangeFolderCommand { get; }
    public RelayCommand ExportDataCommand { get; }
    public RelayCommand ImportDataCommand { get; }
    public RelayCommand BackupNowCommand { get; }
    public RelayCommand OpenBackupsFolderCommand { get; }
    public RelayCommand ChangeBackupFolderCommand { get; }
    public string BackupFolderText => "Backup folder: " + BackupService.BackupsFolder;

    // Which PC makes the daily backup (shared data only), and the backup password
    public bool IsSharedData => BackupService.IsSharedData;
    public string BackupPcText => BackupService.IsBackupPc ? "This PC makes the daily backup of your shared data."
        : BackupService.BackupPc is { Length: > 0 } pc ? $"The daily backup of your shared data is made by {pc}." : "No PC makes the daily backup of your shared data yet.";
    public string BackupPasswordText => BackupService.SavedKey != null
        ? "New backups are protected with your backup password."
        : "Backups aren't protected: anyone who gets a backup file can read it. Set a backup password to change that.";
    public RelayCommand UseThisPcCommand { get; }
    public RelayCommand SetBackupPasswordCommand { get; }
    public RelayCommand RemoveBackupPasswordCommand { get; }

    // Backups list
    public ObservableCollection<DataMaintenanceService.BackupFile> Backups { get; } = new();
    private DataMaintenanceService.BackupFile? _selectedBackup;
    public DataMaintenanceService.BackupFile? SelectedBackup { get => _selectedBackup; set => Set(ref _selectedBackup, value); }
    public RelayCommand RestoreBackupCommand { get; }
    public RelayCommand ReloadCommand { get; }

    // Delete database
    private string _deleteConfirmText = "";
    public string DeleteConfirmText { get => _deleteConfirmText; set { Set(ref _deleteConfirmText, value); DeleteDatabaseCommand.RaiseCanExecuteChanged(); } }
    public RelayCommand DeleteDatabaseCommand { get; }

    // Trash
    public ObservableCollection<TrashItem> Trash { get; } = new();
    private TrashItem? _selectedTrash;
    public TrashItem? SelectedTrash { get => _selectedTrash; set => Set(ref _selectedTrash, value); }
    public bool TrashIsEmpty => Trash.Count == 0;
    public bool BackupsIsEmpty => Backups.Count == 0;
    public RelayCommand RestoreTrashCommand { get; }
    public RelayCommand DeleteTrashForeverCommand { get; }
    public RelayCommand EmptyTrashCommand { get; }

    public DataSettingsViewModel()
    {
        RestoreBackupCommand = new RelayCommand(RestoreBackup, () => SelectedBackup != null);
        ReloadCommand = new RelayCommand(ReloadMainWindow);
        DeleteDatabaseCommand = new RelayCommand(DeleteDatabase, () => DeleteConfirmText == "DELETE");
        RestoreTrashCommand = new RelayCommand(RestoreTrash, () => SelectedTrash != null);
        DeleteTrashForeverCommand = new RelayCommand(DeleteTrashForever, () => SelectedTrash != null);
        EmptyTrashCommand = new RelayCommand(EmptyTrash, () => Trash.Count > 0);
        LoadBackups();
        LoadTrash();

        ChangeFolderCommand = new RelayCommand(ChangeFolder);
        ExportDataCommand = new RelayCommand(ExportData);
        ImportDataCommand = new RelayCommand(ImportData);
        BackupNowCommand = new RelayCommand(BackupNow);
        UseThisPcCommand = new RelayCommand(UseThisPc, () => !BackupService.IsBackupPc);
        SetBackupPasswordCommand = new RelayCommand(SetBackupPassword);
        RemoveBackupPasswordCommand = new RelayCommand(RemoveBackupPassword, () => _protected);
        _protected = BackupService.SavedKey != null;
        OpenBackupsFolderCommand = new RelayCommand(OpenBackupsFolder);
        ChangeBackupFolderCommand = new RelayCommand(ChangeBackupFolder);
    }

    /// <summary>Old app: "Change backup folder" -- point backups at another drive or a cloud-synced folder.</summary>
    private void ChangeBackupFolder()
    {
        if (!CurrentSession.RequireAdmin("change the backup folder")) return;
        var dlg = new OpenFolderDialog { Title = "Choose the folder for automatic backups" };
        if (dlg.ShowDialog() != true) return;
        var chosen = dlg.FolderName;
        if (BackupService.IsInsideDataFolder(chosen))
        {
            MessageBox.Show("Backups can't go in the data folder (where the live files are). Pick a folder somewhere else, ideally another drive.",
                "Backup folder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var def = BackupService.DefaultBackupsFolder;
        AppConfig.SetBackupFolder(string.Equals(Path.GetFullPath(chosen).TrimEnd('\\', '/'), Path.GetFullPath(def).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase) ? null : chosen);
        OnPropertyChanged(nameof(BackupFolderText));
        LoadBackups();
        var ans = MessageBox.Show($"Automatic backups now go to:\n{BackupService.BackupsFolder}\n\nMake a backup there now?", "Backup folder",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ans == MessageBoxResult.Yes) BackupNow();
    }

    private bool _protected;

    private void UseThisPc()
    {
        if (!CurrentSession.RequireAdmin("choose the backup PC")) return;
        BackupService.UseThisPc();
        OnPropertyChanged(nameof(BackupPcText));
        BackupNow();
    }

    private void SetBackupPassword()
    {
        if (!CurrentSession.RequireAdmin("set the backup password")) return;
        var win = new Views.BackupPasswordWindow(choosing: true) { Owner = Application.Current.MainWindow };
        if (win.ShowDialog() != true) return;
        BackupService.SetPassword(win.Password);
        PasswordChanged();
        MessageBox.Show("New backups are now protected.\n\nWrite the password down and keep it away from this PC. Without it, nobody can open these backups on another computer, and it can't be reset.\n\n" +
            "Backups made before now are not protected. They are removed after 30 days, or you can delete them from the backups folder once a new one is made.",
            "Backup password", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void RemoveBackupPassword()
    {
        if (!CurrentSession.RequireAdmin("remove the backup password")) return;
        if (MessageBox.Show("Stop protecting new backups? Anyone who gets a backup file could then read it.\n\nBackups already protected still need their password.",
                "Backup password", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        BackupService.SetPassword(null);
        PasswordChanged();
    }

    private void PasswordChanged()
    {
        _protected = BackupService.SavedKey != null;
        OnPropertyChanged(nameof(BackupPasswordText));
    }

    /// <summary>Stages a restore, asking for the backup password when the file needs one. False = cancelled.</summary>
    private static bool Stage(string path)
    {
        string? password = null;
        while (true)
        {
            try { DataMaintenanceService.RestoreBackup(path, password); return true; }
            catch (BackupPasswordException ex)
            {
                var win = new Views.BackupPasswordWindow(choosing: false, message: ex.Message) { Owner = Application.Current.MainWindow };
                if (win.ShowDialog() != true) return false;
                password = win.Password;
            }
        }
    }

    private void ChangeFolder()
    {
        if (!CurrentSession.RequireAdmin("move the data folder")) return;
        var dlg = new OpenFolderDialog { Title = "Choose a new folder for Mettle Shop Manager data" };
        if (dlg.ShowDialog() != true) return;

        var newFolder = dlg.FolderName;
        if (string.Equals(Path.GetFullPath(newFolder), Path.GetFullPath(CurrentFolder), StringComparison.OrdinalIgnoreCase))
            return;

        var fullNew = Path.GetFullPath(newFolder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        var fullCur = Path.GetFullPath(CurrentFolder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        if (fullNew.StartsWith(fullCur, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Choose a folder that is not inside the current data folder.", "Data folder",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // A folder that already holds Mettle Shop Manager data (e.g. a shared folder another
        // computer uses) must not be overwritten silently.
        bool copy = true;
        if (File.Exists(Path.Combine(newFolder, "mettleshopmanager.db")))
        {
            var ans = MessageBox.Show(
                "That folder already has Mettle Shop Manager data in it.\n\n" +
                "Yes = use the data that's already there (nothing is copied or overwritten).\n" +
                "No = replace it with the data from this computer.\n" +
                "Cancel = don't change anything.",
                "Data folder", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
            if (ans == MessageBoxResult.Cancel) return;
            copy = ans == MessageBoxResult.No;
        }

        try
        {
            if (copy)
            {
                BackupService.BackupNow();   // safety copy in the current folder
                CopyDirectory(CurrentFolder, newFolder);
                // The live database is copied with SQLite's backup API (consistent, includes the WAL).
                var snap = BackupService.SnapshotDatabase();
                try
                {
                    File.Copy(snap, Path.Combine(newFolder, "mettleshopmanager.db"), overwrite: true);
                    foreach (var ext in new[] { "-wal", "-shm" })
                        File.Delete(Path.Combine(newFolder, "mettleshopmanager.db" + ext));
                }
                finally { try { File.Delete(snap); } catch { } }
            }
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            AppConfig.SetCustomDataRoot(newFolder);
            CurrentFolder = newFolder;
            MessageBox.Show(
                (copy ? "Your data has been copied to the new folder. " : "Mettle Shop Manager now uses the data in that folder. ") +
                "Please restart Mettle Shop Manager for the change to take full effect.",
                "Data folder changed", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not move the data folder: {ex.Message}", "Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportData()
    {
        if (!CurrentSession.RequireAdmin("export the data")) return;
        var dlg = new SaveFileDialog
        {
            Title = "Export data",
            Filter = "Backup zip (*.zip)|*.zip",
            FileName = $"MettleShopManager-export-{DateTime.Now:yyyy-MM-dd}.zip"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            if (File.Exists(dlg.FileName)) File.Delete(dlg.FileName);
            // The live database is held open (and part of it may still be in the -wal file), so it
            // is exported from a consistent SQLite snapshot instead of being zipped directly.
            var root = Path.GetFullPath(CurrentFolder);
            var live = Path.GetFullPath(AppDbContext.DbPath);
            var target = Path.GetFullPath(dlg.FileName);
            var snap = BackupService.SnapshotDatabase();
            try
            {
                using var zip = ZipFile.Open(dlg.FileName, ZipArchiveMode.Create);
                zip.CreateEntryFromFile(snap, Path.GetFileName(live));
                foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    var full = Path.GetFullPath(f);
                    if (full.Equals(target, StringComparison.OrdinalIgnoreCase) ||
                        full.StartsWith(live, StringComparison.OrdinalIgnoreCase)) continue; // .db, -wal, -shm
                    try { zip.CreateEntryFromFile(full, Path.GetRelativePath(root, full).Replace('\\', '/')); }
                    catch (IOException) { /* a file another program has locked is skipped */ }
                }
            }
            finally { try { File.Delete(snap); } catch { } }
            MessageBox.Show("Export complete.", "Export data", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not export data: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>
    /// Restores from a backup file of any kind this program understands:
    /// this version's backup zip, a bare database file, or a .json backup from the earlier version.
    /// </summary>
    public void ImportData()
    {
        if (!CurrentSession.RequireAdmin("import a database or backup")) return;
        var dlg = new OpenFileDialog
        {
            Title = "Restore backup file",
            Filter = "All backups (*.zip;*.msmbackup;*.json;*.db;*.sqlite)|*.zip;*.msmbackup;*.json;*.db;*.sqlite|This version's backup (*.zip;*.msmbackup)|*.zip;*.msmbackup|Earlier version's backup (*.json)|*.json|Database file (*.db;*.sqlite)|*.db;*.sqlite",
        };
        if (DataMaintenanceService.LegacyBackupsFolder() is string old) dlg.InitialDirectory = old;
        if (dlg.ShowDialog() != true) return;

        var ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
        var confirm = MessageBox.Show(
            $"Replace all current records (invoices, clients, projects, parts, everything) with \"{Path.GetFileName(dlg.FileName)}\"?\n\n" +
            "A backup of your current data is saved first, and user accounts are kept. The program restarts afterwards.",
            "Restore backup", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            string done;
            if (ext == ".json")
            {
                var imp = DataMaintenanceService.RestoreLegacyJson(dlg.FileName);
                done = "Imported from the earlier version:\n" + string.Join("\n", imp.Counts.Select(c => $"  {c.Key}: {c.Value}")) +
                       (imp.Notes.Count > 0 ? "\n\nNotes:\n" + string.Join("\n", imp.Notes.Distinct().Take(8).Select(n => "  " + n)) : "");
            }
            else if (ext == ".db" || ext == ".sqlite")
            {
                DataMaintenanceService.RestoreDatabaseFile(dlg.FileName);
                done = "The database file is ready to restore.";
            }
            else
            {
                if (!Stage(dlg.FileName)) return;
                done = "The backup is ready to restore.";
            }
            MessageBox.Show(done + "\n\nMettle Shop Manager will now restart" + (ext == ".json" ? "." : " and finish restoring it."), "Restore backup", MessageBoxButton.OK, MessageBoxImage.Information);
            DataMaintenanceService.RestartApp();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not restore that file: {ex.Message}\n\nYour data was not changed, or a backup of it was saved first (Settings > Data & backups).",
                "Restore backup", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BackupNow()
    {
        if (!CurrentSession.RequireAdmin("make a backup")) return;
        try
        {
            var path = BackupService.BackupNow();
            OnPropertyChanged(nameof(LastBackupText));
            LoadBackups();
            MessageBox.Show($"Backup saved to:\n{path}", "Backup complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Backup failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenBackupsFolder()
    {
        MettleShopManager.Services.Shell.Open(BackupService.BackupsFolder);
    }

    private static void CopyDirectory(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var name = Path.GetFileName(file);
            // The live database (and its WAL/SHM side files) is copied separately from a snapshot.
            if (name.StartsWith("mettleshopmanager.db", StringComparison.OrdinalIgnoreCase)) continue;
            File.Copy(file, Path.Combine(destDir, name), overwrite: true);
        }
        foreach (var dir in Directory.GetDirectories(sourceDir))
            CopyDirectory(dir, Path.Combine(destDir, Path.GetFileName(dir)));
    }

    public void LoadBackups()
    {
        Backups.Clear();
        foreach (var b in DataMaintenanceService.ListBackups().Take(30)) Backups.Add(b);
        OnPropertyChanged(nameof(BackupsIsEmpty));
    }

    public void LoadTrash()
    {
        Trash.Clear();
        try
        {
            using var db = new AppDbContext();
            foreach (var t in db.Trash.OrderByDescending(t => t.DeletedAt).ToList()) Trash.Add(t);
        }
        catch { }
        OnPropertyChanged(nameof(TrashIsEmpty));
    }

    private void RestoreBackup()
    {
        if (!CurrentSession.RequireAdmin("restore a backup")) return;
        if (SelectedBackup == null) return;
        var r = MessageBox.Show(
            $"Replace ALL current invoices, clients, expenses, projects and other records with the backup from {SelectedBackup.Saved:g}?\n\n" +
            "User accounts are kept. A backup of your current data is saved first, so you can undo this by restoring that one. " +
            "The app will restart when it's done.",
            "Restore backup", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        try
        {
            if (!Stage(SelectedBackup.Path)) return;
            MessageBox.Show("Mettle Shop Manager will now restart and finish restoring the backup.", "Restore backup",
                MessageBoxButton.OK, MessageBoxImage.Information);
            DataMaintenanceService.RestartApp();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not restore that backup: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>Re-reads everything from the data folder (useful when the folder is shared and
    /// someone else made changes) by rebuilding the main window.</summary>
    private void ReloadMainWindow()
    {
        var current = Application.Current.MainWindow;
        foreach (Window w in Application.Current.Windows)
            if (w != current && w.IsVisible) { try { w.Close(); } catch { } }
        var next = new MainWindow();
        Application.Current.MainWindow = next;
        next.Show();
        current?.Close();
    }

    private void DeleteDatabase()
    {
        if (!CurrentSession.RequireAdmin("delete the database")) return;
        var r = MessageBox.Show(
            "Permanently delete all invoices, estimates, work orders, clients, expenses, payroll, projects and inventory records?\n\n" +
            "User accounts, company information and the price list are kept. A backup is saved first.",
            "Delete database", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;
        try
        {
            DataMaintenanceService.DeleteDatabase();
            DeleteConfirmText = "";
            LoadBackups();
            LoadTrash();
            MessageBox.Show("Database deleted. Users and company information were kept.", "Delete database",
                MessageBoxButton.OK, MessageBoxImage.Information);
            ReloadMainWindow();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not delete the database: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RestoreTrash()
    {
        if (!CurrentSession.RequireAdmin("restore from the trash")) return;
        if (SelectedTrash == null) return;
        var err = AppDbContext.RestoreFromTrash(SelectedTrash.Id);
        if (err != null)
            MessageBox.Show(err, "Can't restore", MessageBoxButton.OK, MessageBoxImage.Warning);
        else
            MessageBox.Show($"{SelectedTrash.KindLabel} \"{SelectedTrash.Label}\" was restored." +
                (AppDbContext.LastRestoreNote is string note ? "\n\n" + note : ""), "Restored",
                MessageBoxButton.OK, MessageBoxImage.Information);
        LoadTrash();
    }

    private void DeleteTrashForever()
    {
        if (!CurrentSession.RequireAdmin("delete records for good")) return;
        if (SelectedTrash == null) return;
        if (MessageBox.Show($"Permanently delete \"{SelectedTrash.Label}\"? This cannot be undone.", "Delete forever",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        using var db = new AppDbContext { SuppressTracking = true };
        var t = db.Trash.Find(SelectedTrash.Id);
        if (t != null) { db.Trash.Remove(t); db.SaveChanges(); }
        LoadTrash();
    }

    private void EmptyTrash()
    {
        if (!CurrentSession.RequireAdmin("empty the trash")) return;
        if (MessageBox.Show("Permanently delete everything in the trash?", "Empty trash",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        using var db = new AppDbContext { SuppressTracking = true };
        db.Trash.RemoveRange(db.Trash.ToList());
        db.SaveChanges();
        LoadTrash();
    }
}
