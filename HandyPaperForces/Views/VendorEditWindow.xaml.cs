using System.Windows;
using HandyPaperForces.Models;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class VendorEditWindow : Window
{
    private readonly VendorEditViewModel _vm;

    public VendorEditWindow(Vendor vendor)
    {
        InitializeComponent();
        _vm = new VendorEditViewModel(vendor);
        DataContext = _vm;
        Title = vendor.Id == 0 ? "New vendor" : "Edit vendor";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Name))
        {
            MessageBox.Show("Vendor name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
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
