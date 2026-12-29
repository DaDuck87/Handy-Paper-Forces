using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class MileageView : UserControl
{
    public MileageView()
    {
        InitializeComponent();
        DataContext = new MileageViewModel();
    }
}
