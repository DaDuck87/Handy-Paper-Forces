using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _vm;

    /// <summary>Set to the logged-in user when the window closes with a successful login.</summary>
    public User? LoggedInUser { get; private set; }

    public LoginWindow()
    {
        InitializeComponent();
        _vm = new LoginViewModel();
        DataContext = _vm;

        if (_vm.IsFirstRun)
        {
            SubtitleText.Text = "Welcome! Create the first admin account to get started.";
            ConfirmPanel.Visibility = Visibility.Visible;
            ActionButton.Content = "Create account";
            ForgotButton.Visibility = Visibility.Collapsed;
        }

        UsernameBox.Focus();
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
            AppConfig.SetRememberedUserId(user.Id);
        else
            AppConfig.ClearRememberedUser();

        LoggedInUser = user;
        DialogResult = true;
    }

    private void Forgot_Click(object sender, RoutedEventArgs e)
    {
        var win = new RecoveryWindow(_vm.Username) { Owner = this };
        win.ShowDialog();
    }
}
