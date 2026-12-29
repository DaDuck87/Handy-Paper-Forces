using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class EmployeeEditWindow : Window
{
    private readonly EmployeeEditViewModel _vm;

    public EmployeeEditWindow(Employee employee)
    {
        InitializeComponent();
        _vm = new EmployeeEditViewModel(employee);
        DataContext = _vm;
        Title = employee.Id == 0 ? "New employee" : "Edit employee";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Name))
        {
            MessageBox.Show("Employee name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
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
