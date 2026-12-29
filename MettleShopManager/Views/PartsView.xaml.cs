using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class PartsView : UserControl
{
    public PartsView()
    {
        InitializeComponent();
        DataContext = new PartsViewModel();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is PartsViewModel vm && vm.Selected != null) vm.Edit();
    }
}
