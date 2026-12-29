using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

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
        var err = RecoveryService.ResetPassword(UsernameBox.Text, KeyBox.Text, NewPasswordBox.Password, ConfirmBox.Password);
        if (err != null) { ErrorText.Text = err; return; }

        MessageBox.Show("Password changed. You can log in with the new password now.", "Password reset",
            MessageBoxButton.OK, MessageBoxImage.Information);
        DialogResult = true;
    }
}
