using System;
using System.IO;
using System.IO.Compression;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Services;
using Microsoft.Win32;

namespace HandyPaperForces.ViewModels;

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

    public DataSettingsViewModel()
    {
        ChangeFolderCommand = new RelayCommand(ChangeFolder);
        ExportDataCommand = new RelayCommand(ExportData);
        ImportDataCommand = new RelayCommand(ImportData);
        BackupNowCommand = new RelayCommand(BackupNow);
        OpenBackupsFolderCommand = new RelayCommand(OpenBackupsFolder);
    }

    private void ChangeFolder()
    {
        var dlg = new OpenFolderDialog { Title = "Choose a new folder for Handy Paper Forces data" };
        if (dlg.ShowDialog() != true) return;

        var newFolder = dlg.FolderName;
        if (string.Equals(Path.GetFullPath(newFolder), Path.GetFullPath(CurrentFolder), StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            CopyDirectory(CurrentFolder, newFolder);
            AppConfig.SetCustomDataRoot(newFolder);
            CurrentFolder = newFolder;
            MessageBox.Show(
                "Your data has been copied to the new folder. Please restart Handy Paper Forces for the change to take full effect.",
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
        var dlg = new SaveFileDialog
        {
            Title = "Export data",
            Filter = "Backup zip (*.zip)|*.zip",
            FileName = $"HandyPaperForces-export-{DateTime.Now:yyyy-MM-dd}.zip"
        };
        if (dlg.ShowDialog() != true) return;

        try
        {
            if (File.Exists(dlg.FileName)) File.Delete(dlg.FileName);
            ZipFile.CreateFromDirectory(CurrentFolder, dlg.FileName);
            MessageBox.Show("Export complete.", "Export data", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not export data: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportData()
    {
        var confirm = MessageBox.Show(
            "Importing will REPLACE your current data (invoices, clients, parts, everything) with the contents of the backup file. " +
            "This cannot be undone. Continue?",
            "Import data", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        var dlg = new OpenFileDialog { Title = "Import data", Filter = "Backup zip (*.zip)|*.zip" };
        if (dlg.ShowDialog() != true) return;

        try
        {
            // Clear the current data folder's contents (but not the folder itself), then extract.
            foreach (var dir in Directory.GetDirectories(CurrentFolder)) Directory.Delete(dir, true);
            foreach (var file in Directory.GetFiles(CurrentFolder)) File.Delete(file);

            ZipFile.ExtractToDirectory(dlg.FileName, CurrentFolder, overwriteFiles: true);

            MessageBox.Show(
                "Import complete. Please restart Handy Paper Forces now.",
                "Import data", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not import data: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BackupNow()
    {
        try
        {
            var path = BackupService.BackupNow();
            OnPropertyChanged(nameof(LastBackupText));
            MessageBox.Show($"Backup saved to:\n{path}", "Backup complete", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Backup failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenBackupsFolder()
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(BackupService.BackupsFolder) { UseShellExecute = true });
    }

    private static void CopyDirectory(string sourceDir, string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var file in Directory.GetFiles(sourceDir))
            File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: true);
        foreach (var dir in Directory.GetDirectories(sourceDir))
            CopyDirectory(dir, Path.Combine(destDir, Path.GetFileName(dir)));
    }
}
