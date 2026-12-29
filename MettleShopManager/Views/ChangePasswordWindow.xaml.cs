using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

/// <summary>Asks a signed-in user for a new password (used when their old one is shorter than the current rule).</summary>
public partial class ChangePasswordWindow : Window
{
    private readonly User _user;
    private readonly string _current;

    public ChangePasswordWindow(User user, string currentPassword)
    {
        InitializeComponent();
        _user = user;
        _current = currentPassword;
        IntroText.Text = $"Hi {user.Username}. Passwords now need at least {Services.AuthService.MinPasswordLength} characters. Pick a new one to keep going.";
        Loaded += (_, _) => NewPasswordBox.Focus();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var err = LoginViewModel.ChangePassword(_user.Id, _current, NewPasswordBox.Password, ConfirmBox.Password);
        if (err != null) { ErrorText.Text = err; return; }
        DialogResult = true;
    }
}
