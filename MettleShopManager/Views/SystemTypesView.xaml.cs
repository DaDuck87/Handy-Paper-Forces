using System.Windows;
using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class SystemTypesView : UserControl
{
    private readonly SystemTypesViewModel _vm = new();
    public SystemTypesView()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    private void Contents_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Selected is not MettleShopManager.Models.SystemType st) { MessageBox.Show("Pick a system first.", "System types"); return; }
        if (st.Id == 0) { MessageBox.Show("Save the new system first.", "System types"); return; }
        new SystemContentsWindow(st) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        Grid.CommitEdit(DataGridEditingUnit.Row, true);
        _vm.SaveCommand.Execute(null);
    }
}
