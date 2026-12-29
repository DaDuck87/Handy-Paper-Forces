using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class UserEditWindow : Window
{
    private readonly UserEditViewModel _vm;

    public UserEditWindow(User user)
    {
        InitializeComponent();
        _vm = new UserEditViewModel(user);
        DataContext = _vm;
        Title = user.Id == 0 ? "New user" : "Edit user";
        if (user.Id == 0) PasswordHint.Text = "";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var error = _vm.Save(PasswordBox.Password, ConfirmPasswordBox.Password);
        if (error != null)
        {
            MessageBox.Show(error, "Can't save", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
