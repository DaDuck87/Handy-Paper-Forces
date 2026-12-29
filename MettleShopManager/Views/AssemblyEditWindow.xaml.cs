using System.Windows;
using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class AssemblyEditWindow : Window
{
    private readonly AssemblyEditViewModel _vm;

    public AssemblyEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new AssemblyEditViewModel(id);
        DataContext = _vm;
        Title = id == null ? "New assembly" : $"Assembly: {_vm.Name}";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ComponentsGrid.CommitEdit(DataGridEditingUnit.Row, true);
        TasksGrid.CommitEdit(DataGridEditingUnit.Row, true);
        var err = _vm.Save();
        if (err != null)
        {
            MessageBox.Show(err, "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
