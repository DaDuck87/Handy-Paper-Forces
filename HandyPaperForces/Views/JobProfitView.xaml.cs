using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class JobProfitView : UserControl
{
    public JobProfitView()
    {
        InitializeComponent();
        DataContext = new JobProfitViewModel();
    }
}
