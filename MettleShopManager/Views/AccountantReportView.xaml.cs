using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class AccountantReportView : UserControl
{
    public AccountantReportView()
    {
        InitializeComponent();
        DataContext = new AccountantReportViewModel();
    }
}
