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

        if (AuthService.PasswordProblem(pw) is string bad) { ErrorText.Text = bad; return; }
        if (pw != ConfirmBox.Password) { ErrorText.Text = "Passwords don't match."; return; }

        using var db = new AppDbContext();
        var company = db.Companies.FirstOrDefault();
        if (company == null || string.IsNullOrEmpty(company.RecoveryKeyHash))
        {
            ErrorText.Text = "No recovery key has been set up for this company.";
            return;
        }
        var now = System.DateTime.Now;
        if (company.RecoveryLockedUntil is System.DateTime until && until > now)
        {
            ErrorText.Text = AuthService.LockedMessage(until, now);
            return;
        }
        if (!AuthService.VerifyPassword(SettingsViewModel.NormalizeRecoveryKey(KeyBox.Text), company.RecoveryKeyHash))
        {
            company.RecoveryFailures++;
            var span = AuthService.LockoutFor(company.RecoveryFailures);
            company.RecoveryLockedUntil = span > System.TimeSpan.Zero ? now + span : null;
            AppDbContext.CurrentUserName = "(recovery key)";
            db.SaveChanges();
            AppDbContext.CurrentUserName = "";
            if (company.RecoveryFailures == AuthService.MaxFailures)
                AppDbContext.LogActivity("(recovery key)", $"Password reset locked after {AuthService.MaxFailures} wrong recovery keys");
            ErrorText.Text = company.RecoveryLockedUntil is System.DateTime lu
                ? AuthService.LockedMessage(lu, now)
                : "That recovery key isn't right.";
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
        user.FailedLogins = 0;
        user.LockedUntil = null;
        company.RecoveryFailures = 0;
        company.RecoveryLockedUntil = null;
        db.SaveChanges();
        AppDbContext.CurrentUserName = "";

        MessageBox.Show("Password changed. You can log in with the new password now.", "Password reset",
            MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }
}
