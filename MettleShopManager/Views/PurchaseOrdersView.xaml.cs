using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class PurchaseOrdersView : UserControl
{
    public PurchaseOrdersView()
    {
        InitializeComponent();
        DataContext = new PurchaseOrdersViewModel();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PurchaseOrdersViewModel vm && vm.Selected != null) vm.Edit();
    }
}
