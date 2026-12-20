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
    public App()
    {
        // Number boxes that save while typing (UpdateSourceTrigger=PropertyChanged) would otherwise
        // be rewritten from the saved value on every keystroke: "1." turns back into "1", so a
        // decimal point can't be typed. Must be set before any TextBox is created.
        FrameworkCompatibilityPreferences.KeepTextBoxDisplaySynchronizedWithTextProperty = false;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Services.KeyboardShortcuts.Register();
        Services.UnsavedChangesGuard.Register();

        // Make sure that *any* unhandled exception, anywhere in the app, shows a message
        // box instead of the app silently vanishing with no explanation.
        // Once the main window is up, an error in one button or screen is reported and the
        // program keeps running, so open editor windows (and unsaved work) aren't lost.
        DispatcherUnhandledException += (s, ex) =>
        {
            LogError(ex.Exception);
            ex.Handled = true;
            if (Current?.MainWindow is HandyPaperForces.MainWindow { IsLoaded: true })
            {
                MessageBox.Show(
                    "Something went wrong, and that action didn't finish:\n\n" + ex.Exception.Message +
                    "\n\nThe details were saved to error-log.txt in the data folder.",
                    "Unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            MessageBox.Show(
                "Handy Paper Forces hit an unexpected error and needs to close:\n\n" + ex.Exception,
                "Unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        };
        AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
        {
            LogError(ex.ExceptionObject);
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
                // Set it aside rather than deleting it, so nothing is ever destroyed outright.
                SqliteConnection.ClearAllPools();
                var aside = AppDbContext.DbPath + $".old-format-{DateTime.Now:yyyyMMddHHmmss}.bak";
                File.Move(AppDbContext.DbPath, aside);
                foreach (var ext in new[] { "-wal", "-shm" })
                    if (File.Exists(AppDbContext.DbPath + ext)) File.Delete(AppDbContext.DbPath + ext);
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
            int recurringMade = 0;
            try { recurringMade = RecurringInvoiceService.GenerateDueInvoices(); } catch { /* best-effort on startup */ }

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
            if (recurringMade > 0)
                MessageBox.Show(mainWindow, $"{recurringMade} recurring invoice(s) were created as drafts.", "Recurring invoices",
                    MessageBoxButton.OK, MessageBoxImage.Information);

            // Now that the real main window is up, let closing *it* end the app normally
            // (we started as OnExplicitShutdown so that the login window closing first
            // didn't shut the whole application down before the main window ever opened).
            ShutdownMode = ShutdownMode.OnMainWindowClose;

            // Look for a newer release on GitHub in the background (silent if offline or up to date).
            _ = CheckForUpdateOnLaunchAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Handy Paper Forces couldn't start up:\n\n" + ex,
                "Startup error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    private async System.Threading.Tasks.Task CheckForUpdateOnLaunchAsync()
    {
        try
        {
            await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(3));
            var info = await UpdateService.CheckForUpdateAsync();
            if (info == null || MainWindow == null) return;
            var answer = MessageBox.Show(MainWindow,
                $"Handy Paper Forces v{info.Version} is available (you have v{UpdateService.CurrentVersion}).\n\n" +
                "Install it now? The program closes, updates and reopens by itself. Save anything you have open first.",
                "Update available", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (answer == MessageBoxResult.Yes)
                await UpdateService.DownloadAndInstallAsync(info);
        }
        catch (Exception ex)
        {
            // No internet, GitHub busy, etc.: never bother the user at startup, just note it.
            LogError("Update check on launch: " + ex.Message);
        }
    }

    private static void LogError(object error)
    {
        try
        {
            File.AppendAllText(Path.Combine(AppDbContext.DataFolder, "error-log.txt"),
                $"---- {DateTime.Now:yyyy-MM-dd HH:mm:ss} (v{UpdateService.CurrentVersion}) ----{Environment.NewLine}{error}{Environment.NewLine}");
        }
        catch { /* logging must never throw */ }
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
