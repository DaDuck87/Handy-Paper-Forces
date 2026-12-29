using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;
using MettleShopManager.Services;

namespace MettleShopManager.Views;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _vm;

    /// <summary>Set to the logged-in user when the window closes with a successful login.</summary>
    public User? LoggedInUser { get; private set; }

    public LoginWindow()
    {
        InitializeComponent();
        // Mettle Shop Manager wordmark, light or dark version to suit the theme.
        BrandLogo.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(ThemeService.IsDark
            ? "pack://application:,,,/Assets/LogoDark.png" : "pack://application:,,,/Assets/LogoLight.png"));
        _vm = new LoginViewModel();
        DataContext = _vm;

        if (_vm.IsFirstRun)
        {
            SubtitleText.Text = "Welcome! Create the first admin account to get started.";
            ConfirmPanel.Visibility = Visibility.Visible;
            ActionButton.Content = "Create account";
            ForgotButton.Visibility = Visibility.Collapsed;
            JoinButton.Visibility = Visibility.Visible;
        }

        UsernameBox.Focus();
    }

    /// <summary>A new PC at a company that already uses the program: point it at the shared data folder
    /// (the one holding mettleshopmanager.db on the network drive) and restart, instead of making a new admin.</summary>
    private void Join_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Pick your company's shared Mettle Shop Manager data folder" };
        if (dlg.ShowDialog(this) != true) return;
        var folder = dlg.FolderName;
        if (!System.IO.File.Exists(System.IO.Path.Combine(folder, "mettleshopmanager.db")))
        {
            MessageBox.Show(this, "That folder doesn't have Mettle Shop Manager data in it (no mettleshopmanager.db).\n\n" +
                "On the PC that already uses the program, the folder is shown under Settings > Data & backups.",
                "Shared data", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var cloud = SessionPresence.CloudSyncName(folder);
        if (cloud != null && MessageBox.Show(this, $"That folder is synced by {cloud}. Sync services can damage a database that several PCs use at once; a network drive or shared folder is safe.\n\nUse it anyway?",
                "Shared data", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        AppConfig.SetCustomDataRoot(folder);
        MessageBox.Show(this, "This PC will now use the shared data. Mettle Shop Manager will restart: sign in with the account your admin made for you.",
            "Shared data", MessageBoxButton.OK, MessageBoxImage.Information);
        var exe = System.Environment.ProcessPath;
        if (exe != null) System.Diagnostics.Process.Start(exe);
        Application.Current.Shutdown();
    }

    private void Action_Click(object sender, RoutedEventArgs e)
    {
        User? user = _vm.IsFirstRun
            ? _vm.CreateFirstAdmin(PasswordBox.Password, ConfirmPasswordBox.Password)
            : _vm.TryLogin(PasswordBox.Password);

        if (user == null) return;

        // Older accounts may still have a short password from before the 8-character rule.
        if (!_vm.IsFirstRun && _vm.MustChangePassword)
        {
            var change = new ChangePasswordWindow(user, PasswordBox.Password) { Owner = this };
            if (change.ShowDialog() != true)
            {
                PasswordBox.Clear();
                _vm.ErrorText = "Set a new password to sign in.";
                return;
            }
        }

        if (RememberMeBox.IsChecked == true)
            RememberedSignInService.Remember(user.Id);
        else
            RememberedSignInService.Forget();

        LoggedInUser = user;
        DialogResult = true;
    }

    private void Forgot_Click(object sender, RoutedEventArgs e)
    {
        var win = new RecoveryWindow(_vm.Username) { Owner = this };
        win.ShowDialog();
    }
}
