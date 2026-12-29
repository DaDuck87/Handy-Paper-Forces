using System.Windows;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class TimeClockEntryEditWindow : Window
{
    private readonly TimeClockEntryEditViewModel _vm;

    public TimeClockEntryEditWindow(int id)
    {
        InitializeComponent();
        _vm = new TimeClockEntryEditViewModel(id);
        DataContext = _vm;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedEmployee == null)
        {
            MessageBox.Show("Please select an employee.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _vm.Save();
        if (!_vm.Saved) return;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
