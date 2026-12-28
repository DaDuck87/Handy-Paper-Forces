using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class ClientsView : UserControl
{
    public ClientsView()
    {
        InitializeComponent();
        if (!HandyPaperForces.Services.PageAccess.CanSeeReceivables)
            ReceivablesTab.Visibility = BalanceColumn.Visibility = System.Windows.Visibility.Collapsed;
        DataContext = new ClientsViewModel();
    }

    private void Grid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => (DataContext as ClientsViewModel)?.View();
}
