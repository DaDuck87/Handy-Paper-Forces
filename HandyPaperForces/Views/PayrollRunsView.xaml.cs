using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class PayrollRunsView : UserControl
{
    public PayrollRunsView()
    {
        InitializeComponent();
        DataContext = new PayrollRunsViewModel();
    }
}
