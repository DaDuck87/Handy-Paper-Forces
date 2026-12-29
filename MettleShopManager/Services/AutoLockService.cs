using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using MettleShopManager.Data;

namespace MettleShopManager.Services;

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
        RememberedSignInService.Forget(); // closing and reopening the program must ask for the password too
        // Open editor windows are NOT closed (that silently threw away unsaved work): their
        // contents are blanked while locked and come back after the same person signs in.
        var hidden = new System.Collections.Generic.List<(Window Win, UIElement Content, Visibility Was)>();
        try
        {
            foreach (Window w in Application.Current.Windows)
                if (w.IsVisible && w.Content is UIElement c)
                {
                    hidden.Add((w, c, c.Visibility));
                    c.Visibility = Visibility.Hidden;
                }

            var previousUserId = CurrentSession.CurrentUser?.Id;

            var login = new Views.LoginWindow { Title = "Mettle Shop Manager - Locked", Topmost = true };
            if (login.ShowDialog() != true || login.LoggedInUser == null)
            {
                Application.Current.Shutdown();
                return;
            }

            CurrentSession.CurrentUser = login.LoggedInUser;
            AppDbContext.CurrentUserName = login.LoggedInUser.Username;

            if (login.LoggedInUser.Id != previousUserId)
            {
                // Different person signed in: close what the previous user had open and
                // rebuild the main window for the new user.
                foreach (Window w in Application.Current.Windows)
                    if (w != main && w.IsVisible) { try { w.Close(); } catch { } }
                var next = new MainWindow();
                Application.Current.MainWindow = next;
                next.Show();
                main.Close();
                hidden.Clear();
            }
        }
        finally
        {
            foreach (var (w, c, was) in hidden)
                try { c.Visibility = was; } catch { }
            _locked = false;
            _lastActivity = DateTime.Now;
        }
    }
}
