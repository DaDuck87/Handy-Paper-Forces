using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using HandyPaperForces.Data;

namespace HandyPaperForces.Services;

/// <summary>
/// Locks the app after a period of no mouse/keyboard activity (Settings > General > Auto-lock,
/// stored per computer). Locking hides the main window and asks for a sign-in again.
/// </summary>
public static class AutoLockService
{
    private static DateTime _lastActivity = DateTime.Now;
    private static DispatcherTimer? _timer;
    private static bool _locked;

    public static void Start()
    {
        if (_timer != null) return;
        InputManager.Current.PreProcessInput += (_, e) =>
        {
            if (e.StagingItem.Input is MouseEventArgs or KeyboardEventArgs or TouchEventArgs)
                _lastActivity = DateTime.Now;
        };
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        _timer.Tick += (_, _) => Check();
        _timer.Start();
    }

    private static void Check()
    {
        var minutes = AppConfig.GetAutoLockMinutes();
        if (minutes <= 0 || _locked) return;
        if ((DateTime.Now - _lastActivity).TotalMinutes < minutes) return;
        Lock();
    }

    public static void Lock()
    {
        var main = Application.Current.MainWindow;
        if (main == null || _locked) return;
        _locked = true;
        try
        {
            // Close any open dialogs first so nothing is left visible behind the lock.
            foreach (Window w in Application.Current.Windows)
                if (w != main && w.IsVisible) { try { w.Close(); } catch { } }

            var previousUserId = CurrentSession.CurrentUser?.Id;
            main.Hide();

            var login = new Views.LoginWindow { Title = "Handy Paper Forces - Locked" };
            if (login.ShowDialog() != true || login.LoggedInUser == null)
            {
                Application.Current.Shutdown();
                return;
            }

            CurrentSession.CurrentUser = login.LoggedInUser;
            AppDbContext.CurrentUserName = login.LoggedInUser.Username;

            if (login.LoggedInUser.Id != previousUserId)
            {
                // Different person signed in: rebuild the main window for them.
                var next = new MainWindow();
                Application.Current.MainWindow = next;
                next.Show();
                main.Close();
            }
            else
            {
                main.Show();
                main.Activate();
            }
        }
        finally
        {
            _locked = false;
            _lastActivity = DateTime.Now;
        }
    }
}
