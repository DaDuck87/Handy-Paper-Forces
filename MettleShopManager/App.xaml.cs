using System;
using System.IO;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

namespace MettleShopManager;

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
        // The updater of the installed version starts a new version like this before installing it: load what
        // every start needs (the window toolkit is loaded by now, the database engine here) and leave.
        if (e.Args.Contains(UpdateService.StartCheckArgument))
        {
            using (var c = new SqliteConnection("Data Source=:memory:")) c.Open();
            // Loaded here so that a virus scan of it happens now, not when the updated program opens.
            System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(typeof(AppDbContext).Module.ModuleHandle);
            Environment.Exit(0);
        }
        UpdateService.UpdaterHome = () => NameChangeService.UpdaterHome;
        var renamed = false;
        try { renamed = NameChangeService.CarryOver(e.Args); } catch (Exception ex) { LogError("Name change: " + ex); }
        Services.AppLifetime.Shutdown = () => Current.Shutdown();
        Services.AppLifetime.ShutdownForUpdate = () => { Services.UnsavedChangesGuard.BypassAll(); Current.Shutdown(); };
        Services.KeyboardShortcuts.Register();
        Services.UnsavedChangesGuard.Register();
        Services.DoubleClickGuard.Register();
        Services.WindowFit.Register();
        Services.NestedScrollFix.Register();
        Services.SaveFeedback.Register();

        // Make sure that *any* unhandled exception, anywhere in the app, shows a message
        // box instead of the app silently vanishing with no explanation.
        // Once the main window is up, an error in one button or screen is reported and the
        // program keeps running, so open editor windows (and unsaved work) aren't lost.
        DispatcherUnhandledException += (s, ex) =>
        {
            LogError(ex.Exception);
            ex.Handled = true;
            if (Current?.MainWindow is MettleShopManager.MainWindow { IsLoaded: true })
            {
                if (ex.Exception is DbUpdateConcurrencyException)
                {
                    MessageBox.Show("Someone else saved this same record at the same moment, so your save was stopped (nothing was overwritten).\n\n" +
                        "Close the window, open the record again to see their changes, then redo yours.",
                        "Changed by someone else", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (ex.Exception is DbUpdateException { InnerException: Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 19 } sq } && sq.Message.Contains("UNIQUE"))
                {
                    MessageBox.Show("Another PC used this number at the same moment. Save again and this record takes the next free number.",
                        "Number already used", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (ex.Exception.GetBaseException() is Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 5 or 6 })
                {
                    MessageBox.Show("The database is busy (another PC is saving). Wait a moment and try again.",
                        "Database busy", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                MessageBox.Show(
                    "Something went wrong, and that action didn't finish:\n\n" + ex.Exception.Message +
                    "\n\nThe details were saved to error-log.txt in the data folder.",
                    "Unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            MessageBox.Show(
                "Mettle Shop Manager hit an unexpected error and needs to close:\n\n" + ex.Exception,
                "Unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        };
        AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
        {
            LogError(ex.ExceptionObject);
            MessageBox.Show(
                "Mettle Shop Manager hit an unexpected error and needs to close:\n\n" + ex.ExceptionObject,
                "Unexpected error", MessageBoxButton.OK, MessageBoxImage.Error);
        };

        try
        {
            // (The PDF library is set up when the first printout is made, not here: loading it,
            // and its scan of the installed fonts, slowed every start.)
            Mark("start");

            // Light/dark theme must be applied before any window is created.
            try { ThemeService.Apply(this); } catch { /* fall back to the light palette */ }
            Mark("theme");

            // First start after an update: opening can take longer (backup, database upgrade), so say so.
            Views.UpdateWindow? finishing = null;
            if (UpdateService.FinishingUpdate && !UpdateService.UpdateWasUndone)
                try { finishing = Views.UpdateWindow.ShowFinishing(); } catch { }

            // A restore chosen last session is finished here, before anything opens the database.
            var restoreMsg = DataMaintenanceService.ApplyPendingRestore();
            if (restoreMsg != null)
                MessageBox.Show(restoreMsg, "Restore backup", MessageBoxButton.OK,
                    restoreMsg.StartsWith("Backup restored") ? MessageBoxImage.Information : MessageBoxImage.Warning);

            // Was the last update undone by the update helper? (Read before anything else can fail.)
            var failedUpdate = UpdateService.TakeFailedUpdateNote();

            // A shared data folder (network drive) that can't be reached: never quietly fall back to
            // this PC's own (different) data.
            while (AppConfig.GetConfiguredDataRoot() is string shared && !Directory.Exists(shared))
            {
                var ans = MessageBox.Show(
                    $"The shared data folder can't be reached:\n\n{shared}\n\nCheck that this PC is on the network and the drive is connected.\n\n" +
                    "Yes = try again\nNo = use this PC's own data instead (until you pick the shared folder again in Settings > Data & backups)\nCancel = close",
                    "Shared data folder", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
                if (ans == MessageBoxResult.Cancel) { Shutdown(); return; }
                if (ans == MessageBoxResult.No) { AppConfig.ClearCustomDataRoot(); break; }
            }
            Mark("data folder");

            // Rollback journal, not WAL: WAL can't be used safely on a network share. This has to
            // happen before anything opens the database (it can't switch while a connection is open).
            DatabaseHealth.UseRollbackJournal(AppDbContext.DbPath);
            Mark("journal mode");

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

            // Another PC sharing this data folder may already run a newer version that upgraded
            // the database. An older copy must not write to it.
            var unknown = DatabaseHealth.UnknownMigrations(db);
            if (unknown.Count > 0 && failedUpdate is { NotInstalled: false } fu && OfferPreUpdateRestore(fu.Version))
                return;
            if (unknown.Count > 0)
            {
                MessageBox.Show(
                    "This data was upgraded by a newer version of Mettle Shop Manager (probably on another PC that shares the data folder).\n\n" +
                    $"This PC has v{UpdateService.CurrentVersion}. Update this PC first (download the latest release), then open the program again.",
                    "Newer data", MessageBoxButton.OK, MessageBoxImage.Warning);
                Shutdown();
                return;
            }

            // Back up before upgrading the database, so a failed or interrupted upgrade can be undone.
            if (File.Exists(AppDbContext.DbPath) && db.Database.GetPendingMigrations().Any())
            {
                try { BackupService.BackupNow($"before-v{UpdateService.CurrentVersion}", BackupService.PreUpgradeFolder); }
                catch (Exception bex)
                {
                    LogError("Pre-upgrade backup: " + bex);
                    if (MessageBox.Show(
                            "Before updating your database to this version the program makes a backup, but the backup failed:\n\n" + bex.Message +
                            "\n\nContinue without a backup?", "Backup before upgrade", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                    {
                        Shutdown();
                        return;
                    }
                }
            }

            Mark("version check + pre-upgrade backup");
            db.Database.Migrate();
            DatabaseHealth.UseRollbackJournal(AppDbContext.DbPath); // a brand-new database is created in WAL mode
            Mark("database upgrade");

            // Integrity + foreign-key check, duplicate numbers, one-number-per-record indexes.
            try
            {
                var problems = DatabaseHealth.Check();
                if (problems.Count > 0)
                {
                    LogError("Database check: " + string.Join(" | ", problems));
                    _startupWarnings.Add("The start-up database check found:\n\n- " + string.Join("\n- ", problems));
                }
            }
            catch (Exception hex) { LogError("Database check failed: " + hex.Message); }
            UpdateService.ConfirmStarted(); // tells a waiting update helper this version opened fine
            if (NameChangeService.StartedUnderPreviousName)
            {
                // (The backup also lets go of the database, which is renamed next.)
                if (!NameChangeService.BackUpFirst())
                    _startupWarnings.Add("The program's folders get a new name in this version, but not without a backup, and that couldn't be made. " +
                        "Your data is fine and works as before. Check the backup folder in Settings > Data & backups; the program tries again at the next start.");
                else if (NameChangeService.ReopenUnderNewName()) { finishing?.Close(); Shutdown(); return; }
            }
            else
            {
                if (renamed) UpdateService.SetJustUpdated();
                System.Threading.Tasks.Task.Run(NameChangeService.TidyUp);
            }
            UpdateService.CleanupOldDownloads();
            if (failedUpdate is { } fail)
            {
                LogError($"Update to v{fail.Version} " + (fail.NotInstalled ? "not installed (safety copy failed)" : "undone (new version didn't confirm it opened)"));
                _startupWarnings.Add(fail.NotInstalled
                    ? $"The update to v{fail.Version} wasn't installed: a safety copy of the current version couldn't be made first (disk full, or the folder is locked?). You're still on v{UpdateService.CurrentVersion}."
                    : $"The update to v{fail.Version} didn't open properly, so it was undone automatically. You're on v{UpdateService.CurrentVersion}, with your data as it was." +
                      "\n\nIf it happens again, save a diagnostics file (Help > Export diagnostics) and send it along.");
            }
            Mark("database check");

            // Working-day calendar for project scheduling (Settings > General > Shop hours).
            try
            {
                var co = db.Companies.FirstOrDefault();
                if (co != null) Models.ShopCalendar.Load(co);
                Models.ShopCalendar.LoadExceptions(db.ShopDayExceptions.ToList());
            }
            catch { }

            // One-time preload of the system types (Signature, Perfect Fit, ...) and their components.
            try { AppDbContext.SeedSystemsIfNeeded(); } catch { }

            // Deleted records older than 30 days are removed from the trash.
            try { AppDbContext.PurgeOldTrash(); } catch { }

            // The shop plan catches up with today (work not done yet never sits in the past).
            try { ShopScheduler.FirstRunLocks(); ShopScheduler.RunAll(); } catch (Exception ex) { LogError(ex); }
            Mark("calendar, seed, trash purge");

            // Auto-generate any invoices whose recurring schedule has come due.
            int recurringMade = 0;
            try { recurringMade = RecurringInvoiceService.GenerateDueInvoices(); } catch { /* best-effort on startup */ }
            Mark("recurring invoices");

            // Backups used to sit inside the data folder next to the live files: move them out once.
            // (Shared data: only on the PC that makes the backups.)
            try { if (BackupService.IsBackupPc) BackupService.MoveOldBackupsOutOfDataFolder(); } catch (Exception mex) { LogError("Moving old backups: " + mex); }

            // Daily local backup. Never blocks start-up, but a failure is shown once the window is up.
            try { BackupService.RunDailyBackupIfNeeded(); }
            catch (Exception bex)
            {
                LogError("Daily backup: " + bex);
                var last = BackupService.GetLastBackupDate();
                _startupWarnings.Add("Today's automatic backup failed:\n" + bex.Message +
                    "\n\nLast good backup: " + (last is DateTime d ? d.ToString("g") : "none") +
                    ".\nCheck the backup folder in Settings > Data & backups.");
            }
            Mark("daily backup");

            // "Keep me logged in": if a remembered user is on file and still a valid, active
            // account, skip the login screen entirely. (Checked against the database, not just the file.)
            var rememberedUser = RememberedSignInService.Find();

            if (rememberedUser != null)
            {
                Services.CurrentSession.CurrentUser = rememberedUser;
            }
            else
            {
                var login = new Views.LoginWindow();
                if (UpdateService.JustUpdated) BringToFrontOnce(login);
                finishing?.Close();
                Mark("before login screen");
                _clock.Stop(); // time spent typing a password isn't start-up time
                var shown = login.ShowDialog();
                _clock.Start();
                Mark("login (excluding typing)");
                if (shown != true || login.LoggedInUser == null)
                {
                    Shutdown();
                    return;
                }

                Services.CurrentSession.CurrentUser = login.LoggedInUser;
            }

            AppDbContext.CurrentUserName = Services.CurrentSession.CurrentUser?.Username ?? "";
            AutoLockService.Start();

            // Shared data: the first PC an Admin signs in on makes the daily backups (changeable in
            // Settings > Data & backups), and Admins hear about it if those backups stop.
            if (Services.CurrentSession.RealIsAdmin)
                try
                {
                    if (BackupService.ClaimIfUnassigned())
                    {
                        _startupWarnings.Add("This PC now makes the daily backup of your shared data. Other PCs no longer keep their own copies.\n\n" +
                            "To use a different PC, open Settings > Data & backups on it and click \"Use this PC for daily backups\".");
                        BackupService.MoveOldBackupsOutOfDataFolder();
                        BackupService.RunDailyBackupIfNeeded();
                    }
                    else if (BackupService.StaleBackupWarning() is string stale) _startupWarnings.Add(stale);
                }
                catch (Exception bex)
                {
                    LogError("Shared backup: " + bex);
                    _startupWarnings.Add("The backup of your shared data failed:\n" + bex.Message + "\n\nCheck Settings > Data & backups.");
                }

            // Other PCs / copies using the same data folder right now.
            Mark("sign-in");
            var others = SessionPresence.Others();
            SessionPresence.Start(AppDbContext.CurrentUserName);
            RecordPresence.Install();
            Shell.ShowError = msg => Dispatcher.BeginInvoke(() => MessageBox.Show(msg, "Open", MessageBoxButton.OK, MessageBoxImage.Warning));
            if (others.Count > 0)
            {
                var cloud = SessionPresence.CloudSyncName(AppDbContext.DataFolder);
                _startupWarnings.Add("Mettle Shop Manager is also open on: " + string.Join(", ", others) + ".\n\n" +
                    "You can both work at the same time. If you both change the same record, the second person to save is warned before anything is overwritten." +
                    (cloud == null ? "" : $"\n\nCaution: the data folder is inside {cloud}. Cloud sync copies whole files and can damage a database that two PCs use at once. " +
                        "Put the data folder on a network share or NAS (\\\\server\\share) instead, or only use it on one PC at a time."));
            }

            Mark("other-PC check");
            var mainWindow = new MainWindow();
            Mark("main window built");
            MainWindow = mainWindow;
            if (UpdateService.JustUpdated) BringToFrontOnce(mainWindow);
            mainWindow.ContentRendered += (_, _) => { Mark("main window on screen"); WriteStartupTimes(); };
            mainWindow.Show();
            finishing?.Close();
            foreach (var w in _startupWarnings)
                MessageBox.Show(mainWindow, w, "Mettle Shop Manager", MessageBoxButton.OK,
                    w.StartsWith("Mettle Shop Manager is also open") ? MessageBoxImage.Information : MessageBoxImage.Warning);
            _startupWarnings.Clear();
            if (recurringMade > 0)
                MessageBox.Show(mainWindow, $"{recurringMade} recurring invoice(s) were created as drafts.", "Recurring invoices",
                    MessageBoxButton.OK, MessageBoxImage.Information);

            // Now that the real main window is up, let closing *it* end the app normally
            // (we started as OnExplicitShutdown so that the login window closing first
            // didn't shut the whole application down before the main window ever opened).
            ShutdownMode = ShutdownMode.OnMainWindowClose;

            // Updates are manual only (Settings > Check for updates); nothing is checked at start-up.
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Mettle Shop Manager couldn't start up:\n\n" + ex,
                "Startup error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    private readonly System.Collections.Generic.List<string> _startupWarnings = new();

    /// <summary>After an update the program is opened by the helper, and Windows then tends to put it behind
    /// whatever is on screen. Being topmost for a moment puts the window where it can be seen.</summary>
    private static void BringToFrontOnce(Window w)
    {
        w.Topmost = true;
        w.ContentRendered += (_, _) => { w.Activate(); w.Topmost = false; };
    }

    /// <summary>After an undone update whose new version had already upgraded the database: offer the
    /// backup taken just before that upgrade. True when a restore was started (the app restarts).</summary>
    private bool OfferPreUpdateRestore(string failedVersion)
    {
        try
        {
            var backup = DataMaintenanceService.ListBackups()
                .Where(b => b.Path.Contains($"-before-v{failedVersion}", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(b => b.Saved).FirstOrDefault();
            if (backup == null) return false;
            var r = MessageBox.Show(
                $"The update to v{failedVersion} didn't open properly and was undone, but it had already updated your database.\n\n" +
                $"Restore the backup taken just before that update ({backup.Saved:g})? Changes made since then would be lost " +
                "(there shouldn't be any, since the new version never opened).\n\nYes is recommended. No closes the program.",
                "Update undone", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) { Shutdown(); return true; }
            SqliteConnection.ClearAllPools();
            DataMaintenanceService.StageRestore(backup.Path);
            DataMaintenanceService.RestartApp();
            return true;
        }
        catch (Exception ex)
        {
            LogError("Pre-update restore: " + ex);
            return false;
        }
    }

    // ---- Start-up timing (written to startup-times.txt in the data folder, last start only) ----
    private static readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private static readonly System.Collections.Generic.List<(string Step, long Ms)> _marks = new();
    private static long _lastMark;
    private static double _preAppMs = -1;
    private static void Mark(string step)
    {
        if (_preAppMs < 0)
            try { _preAppMs = (DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds - _clock.ElapsedMilliseconds; } catch { _preAppMs = 0; }
        var now = _clock.ElapsedMilliseconds;
        _marks.Add((step, now - _lastMark));
        _lastMark = now;
    }
    private static void WriteStartupTimes()
    {
        try
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Mettle Shop Manager v{UpdateService.CurrentVersion} start-up, {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Process start to first App code: {_preAppMs:0} ms (loading .NET and the program)");
            foreach (var (step, ms) in _marks) sb.AppendLine($"{ms,7} ms  {step}");
            sb.AppendLine($"{_clock.ElapsedMilliseconds,7} ms  total in App (login typing excluded)");
            File.WriteAllText(DiagnosticsService.StartupTimesFile, sb.ToString());
        }
        catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SessionPresence.Stop();
        base.OnExit(e);
    }

    internal static void LogError(object error) =>
        ErrorLog.Append(AppDbContext.DataFolder,
            $"---- {DateTime.Now:yyyy-MM-dd HH:mm:ss} (v{UpdateService.CurrentVersion}) ----{Environment.NewLine}{error}");

    private static bool HasMigrationsHistory(string dbPath)
    {
        using var conn = new SqliteConnection($"Data Source={dbPath}");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name='__EFMigrationsHistory'";
        return cmd.ExecuteScalar() != null;
    }
}
