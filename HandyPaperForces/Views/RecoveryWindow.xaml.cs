using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Services;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class RecoveryWindow : Window
{
    public RecoveryWindow(string username)
    {
        InitializeComponent();
        UsernameBox.Text = username;
        if (string.IsNullOrWhiteSpace(username)) UsernameBox.Focus(); else KeyBox.Focus();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";
        var username = UsernameBox.Text.Trim();
        var pw = NewPasswordBox.Password;

        if (pw.Length < 4) { ErrorText.Text = "Password must be at least 4 characters."; return; }
        if (pw != ConfirmBox.Password) { ErrorText.Text = "Passwords don't match."; return; }

        using var db = new AppDbContext();
        var company = db.Companies.FirstOrDefault();
        if (company == null || string.IsNullOrEmpty(company.RecoveryKeyHash))
        {
            ErrorText.Text = "No recovery key has been set up for this company.";
            return;
        }
        if (!AuthService.VerifyPassword(SettingsViewModel.NormalizeRecoveryKey(KeyBox.Text), company.RecoveryKeyHash))
        {
            ErrorText.Text = "That recovery key isn't right.";
            return;
        }
        var lowered = username.ToLower();
        var user = db.Users.FirstOrDefault(u => u.Username.ToLower() == lowered);
        if (user == null || user.Role != "Admin")
        {
            ErrorText.Text = "No Admin account with that username.";
            return;
        }

        AppDbContext.CurrentUserName = "(recovery key)";
        user.PasswordHash = AuthService.HashPassword(pw);
        user.Active = true;
        db.SaveChanges();
        AppDbContext.CurrentUserName = "";

        MessageBox.Show("Password changed. You can log in with the new password now.", "Password reset",
            MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }
}
