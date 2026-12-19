using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class PartsView : UserControl
{
    public PartsView()
    {
        InitializeComponent();
        DataContext = new PartsViewModel();
    }
}
