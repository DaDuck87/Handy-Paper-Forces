using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class AssembliesView : UserControl
{
    private readonly AssembliesViewModel _vm = new();
    public AssembliesView()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => _vm.Edit();
}
