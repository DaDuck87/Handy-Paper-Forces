using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class ARAgingView : UserControl
{
    public ARAgingView()
    {
        InitializeComponent();
        DataContext = new ARAgingViewModel();
    }
}
