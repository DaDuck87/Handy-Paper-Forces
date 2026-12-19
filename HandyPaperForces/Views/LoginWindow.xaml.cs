using System.Windows;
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
        }

        UsernameBox.Focus();
    }

    private void Action_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsFirstRun)
        {
            var user = _vm.CreateFirstAdmin(PasswordBox.Password, ConfirmPasswordBox.Password);
            if (user == null) return;
            LoggedInUser = user;
            DialogResult = true;
        }
        else
        {
            var user = _vm.TryLogin(PasswordBox.Password);
            if (user == null) return;
            LoggedInUser = user;
            DialogResult = true;
        }
    }
}
