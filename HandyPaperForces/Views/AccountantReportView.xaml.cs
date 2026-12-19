using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class AccountantReportView : UserControl
{
    public AccountantReportView()
    {
        InitializeComponent();
        DataContext = new AccountantReportViewModel();
    }
}
