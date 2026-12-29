using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class ExpenseEditWindow : Window
{
    private readonly ExpenseEditViewModel _vm;

    public ExpenseEditWindow(Expense expense)
    {
        InitializeComponent();
        _vm = new ExpenseEditViewModel(expense);
        DataContext = _vm;
        Title = expense.Id == 0 ? "New expense" : "Edit expense";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Description))
        {
            MessageBox.Show("A description is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!_vm.Save()) return;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
