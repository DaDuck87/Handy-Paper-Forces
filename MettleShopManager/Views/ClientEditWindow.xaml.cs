using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class ClientEditWindow : Window
{
    private readonly ClientEditViewModel _vm;

    public ClientEditWindow(Client client)
    {
        InitializeComponent();
        _vm = new ClientEditViewModel(client);
        DataContext = _vm;
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is "Company" or "DisplayName" or "Contact" or "Email" or "Phone") _vm.RefreshDuplicate();
        };
        Title = client.Id == 0 ? "New client" : "Edit client";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Company) && string.IsNullOrWhiteSpace(_vm.DisplayName) && string.IsNullOrWhiteSpace(_vm.Contact))
        {
            MessageBox.Show("Enter a company or contact name.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (_vm.DuplicateWarning.StartsWith("A client with this name"))
        {
            MessageBox.Show(_vm.DuplicateWarning, "Duplicate client", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!_vm.Save()) return;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
