using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class FabricationComponentsView : UserControl
{
    public FabricationComponentsView()
    {
        InitializeComponent();
        DataContext = new FabricationComponentsViewModel();
    }
}
