using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class RfqsView : UserControl
{
    private readonly RfqsViewModel _vm = new();
    public RfqsView()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => _vm.Edit();
}
