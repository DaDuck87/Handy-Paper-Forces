using System;
using System.IO;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

namespace HandyPaperForces;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        QuestPDF.Settings.License = LicenseType.Community;

        using var db = new AppDbContext();

        // Beta-transition safety net: earlier 0.1.0 builds created the db with
        // EnsureCreated() (no migrations history table). Trying to Migrate() straight
        // against that file would fail with "table already exists". Since this app is
        // brand new and this is a one-time schema jump, if we find an old-style db with
        // no migrations history, reset it so Migrate() can lay down the current schema
        // cleanly. (This only ever triggers once, for the very first 0.1.0 installs.)
        if (File.Exists(AppDbContext.DbPath) && !HasMigrationsHistory(AppDbContext.DbPath))
        {
            File.Delete(AppDbContext.DbPath);
        }

        db.Database.Migrate();

        // Auto-generate any invoices whose recurring schedule has come due.
        try { RecurringInvoiceService.GenerateDueInvoices(); } catch { /* best-effort on startup */ }

        // Best-effort local backup -- never blocks startup on failure.
        try { BackupService.RunDailyBackupIfNeeded(); } catch { /* best-effort on startup */ }

        var login = new Views.LoginWindow();
        if (login.ShowDialog() != true || login.LoggedInUser == null)
        {
            Shutdown();
            return;
        }

        Services.CurrentSession.CurrentUser = login.LoggedInUser;

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    private static bool HasMigrationsHistory(string dbPath)
    {
        using var conn = new SqliteConnection($"Data Source={dbPath}");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name='__EFMigrationsHistory'";
        return cmd.ExecuteScalar() != null;
    }
}
