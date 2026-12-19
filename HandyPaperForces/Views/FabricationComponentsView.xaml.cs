using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class FabricationComponentsView : UserControl
{
    public FabricationComponentsView()
    {
        InitializeComponent();
        DataContext = new FabricationComponentsViewModel();
    }
}
