using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class VendorEditWindow : Window
{
    private readonly VendorEditViewModel _vm;

    public VendorEditWindow(Vendor vendor)
    {
        InitializeComponent();
        _vm = new VendorEditViewModel(vendor);
        DataContext = _vm;
        if (vendor.Id != 0 && !MettleShopManager.Services.PageAccess.CanSeeTaxIds)
            TaxIdLabel.Visibility = TaxIdBox.Visibility = Visibility.Collapsed; // saving keeps the stored one
        Title = vendor.Id == 0 ? "New vendor" : "Edit vendor";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Validate() is string err)
        {
            MessageBox.Show(err, "Vendor", MessageBoxButton.OK, MessageBoxImage.Warning);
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
