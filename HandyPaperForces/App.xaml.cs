using System;
using System.IO;
using System.Linq;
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
        Services.KeyboardShortcuts.Register();

        // Make sure that *any* unhandled exception, anywhere in the app, shows a message
        // box instead of the app silently vanishing with no explanation.
        DispatcherUnhandledException += (s, ex) =>
        {
            MessageBox.Show(
                "Handy Paper Forces hit an unexpected error and needs to close:\n\n" + ex.Exception,
                "Unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
            ex.Handled = true;
            Shutdown();
        };
        AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
        {
            MessageBox.Show(
                "Handy Paper Forces hit an unexpected error and needs to close:\n\n" + ex.ExceptionObject,
                "Unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
        };

        try
        {
            QuestPDF.Settings.License = LicenseType.Community;

            // Light/dark theme must be applied before any window is created.
            try { ThemeService.Apply(this); } catch { /* fall back to the light palette */ }

            // A restore chosen last session is finished here, before anything opens the database.
            var restoreMsg = DataMaintenanceService.ApplyPendingRestore();
            if (restoreMsg != null)
                MessageBox.Show(restoreMsg, "Restore backup", MessageBoxButton.OK,
                    restoreMsg.StartsWith("Backup restored") ? MessageBoxImage.Information : MessageBoxImage.Warning);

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

            // Working-day calendar for project scheduling (Settings > General > Shop hours).
            try
            {
                var co = db.Companies.FirstOrDefault();
                if (co != null) Models.ShopCalendar.Load(co);
            }
            catch { }

            // One-time preload of the system types (Signature, Perfect Fit, ...) and their components.
            try { AppDbContext.SeedSystemsIfNeeded(); } catch { }

            // Deleted records older than 30 days are removed from the trash.
            try { AppDbContext.PurgeOldTrash(); } catch { }

            // Auto-generate any invoices whose recurring schedule has come due.
            try { RecurringInvoiceService.GenerateDueInvoices(); } catch { /* best-effort on startup */ }

            // Best-effort local backup -- never blocks startup on failure.
            try { BackupService.RunDailyBackupIfNeeded(); } catch { /* best-effort on startup */ }

            // "Keep me logged in": if a remembered user is on file and still a valid, active
            // account, skip the login screen entirely.
            Models.User? rememberedUser = null;
            var rememberedId = AppConfig.GetRememberedUserId();
            if (rememberedId.HasValue)
                rememberedUser = db.Users.FirstOrDefault(u => u.Id == rememberedId.Value && u.Active);

            if (rememberedUser != null)
            {
                Services.CurrentSession.CurrentUser = rememberedUser;
            }
            else
            {
                if (rememberedId.HasValue) AppConfig.ClearRememberedUser(); // stale/deactivated -- stop trying it

                var login = new Views.LoginWindow();
                if (login.ShowDialog() != true || login.LoggedInUser == null)
                {
                    Shutdown();
                    return;
                }

                Services.CurrentSession.CurrentUser = login.LoggedInUser;
            }

            AppDbContext.CurrentUserName = Services.CurrentSession.CurrentUser?.Username ?? "";
            AutoLockService.Start();

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();

            // Now that the real main window is up, let closing *it* end the app normally
            // (we started as OnExplicitShutdown so that the login window closing first
            // didn't shut the whole application down before the main window ever opened).
            ShutdownMode = ShutdownMode.OnMainWindowClose;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Handy Paper Forces couldn't start up:\n\n" + ex,
                "Startup error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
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
