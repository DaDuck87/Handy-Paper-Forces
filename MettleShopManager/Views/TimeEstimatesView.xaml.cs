using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class TimeEstimatesView : UserControl
{
    public TimeEstimatesView()
    {
        InitializeComponent();
        DataContext = new TimeEstimatesViewModel();
    }
}
