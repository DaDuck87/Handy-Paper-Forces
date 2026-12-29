using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class MileageEditWindow : Window
{
    private readonly MileageEditViewModel _vm;

    public MileageEditWindow(MileageEntry entry)
    {
        InitializeComponent();
        _vm = new MileageEditViewModel(entry);
        DataContext = _vm;
        Title = entry.Id == 0 ? "New mileage entry" : "Edit mileage entry";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Purpose))
        {
            MessageBox.Show("A purpose is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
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
