using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class TimeClockView : UserControl
{
    public TimeClockView()
    {
        InitializeComponent();
        DataContext = new TimeClockViewModel();
    }
}
