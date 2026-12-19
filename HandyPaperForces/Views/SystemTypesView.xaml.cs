using System.Windows;
using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class SystemTypesView : UserControl
{
    private readonly SystemTypesViewModel _vm = new();
    public SystemTypesView()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        Grid.CommitEdit(DataGridEditingUnit.Row, true);
        _vm.SaveCommand.Execute(null);
    }
}
