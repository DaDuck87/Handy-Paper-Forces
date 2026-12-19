using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class TimeEstimatesView : UserControl
{
    public TimeEstimatesView()
    {
        InitializeComponent();
        DataContext = new TimeEstimatesViewModel();
    }
}
