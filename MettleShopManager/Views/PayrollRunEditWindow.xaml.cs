using System.Windows;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class PayrollRunEditWindow : Window
{
    private readonly PayrollRunEditViewModel _vm;

    public PayrollRunEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new PayrollRunEditViewModel(id);
        DataContext = _vm;
        Title = id == null ? "New payroll run" : "Edit payroll run";
        HeaderText.Text = Title;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!_vm.Save()) return;
        HeaderText.Text = "Edit payroll run";
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
