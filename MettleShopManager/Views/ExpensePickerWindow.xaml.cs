using System.Collections.Generic;
using System.Linq;
using System.Windows;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class ExpensePickerWindow : Window
{
    private readonly ExpensePickerViewModel _vm;

    public List<ExpensePickerItemViewModel> SelectedExpenses { get; private set; } = new();

    public ExpensePickerWindow(int clientId)
    {
        InitializeComponent();
        _vm = new ExpensePickerViewModel(clientId);
        DataContext = _vm;
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        SelectedExpenses = _vm.Expenses.Where(x => x.IsChecked).ToList();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
