using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class RfisView : UserControl
{
    private readonly RfisViewModel _vm = new();
    public RfisView()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => _vm.Edit();
}
