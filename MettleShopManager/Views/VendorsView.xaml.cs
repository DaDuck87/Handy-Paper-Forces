using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class VendorsView : UserControl
{
    public VendorsView()
    {
        InitializeComponent();
        DataContext = new VendorsViewModel();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is VendorsViewModel vm && vm.Selected != null) vm.View();
    }
}
