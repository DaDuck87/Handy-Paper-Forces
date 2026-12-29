using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class ClientsView : UserControl
{
    public ClientsView()
    {
        InitializeComponent();
        if (!MettleShopManager.Services.PageAccess.CanSeeReceivables)
            ReceivablesTab.Visibility = BalanceColumn.Visibility = System.Windows.Visibility.Collapsed;
        DataContext = new ClientsViewModel();
    }

    private void Grid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => (DataContext as ClientsViewModel)?.View();
}
