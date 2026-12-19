using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class HousePartsView : UserControl
{
    public HousePartsView()
    {
        InitializeComponent();
        DataContext = new HousePartsViewModel();
    }
}
