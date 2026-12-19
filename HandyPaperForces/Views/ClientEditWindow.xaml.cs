using System.Windows;
using HandyPaperForces.Models;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class ClientEditWindow : Window
{
    private readonly ClientEditViewModel _vm;

    public ClientEditWindow(Client client)
    {
        InitializeComponent();
        _vm = new ClientEditViewModel(client);
        DataContext = _vm;
        Title = client.Id == 0 ? "New client" : "Edit client";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Company))
        {
            MessageBox.Show("Company name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _vm.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
