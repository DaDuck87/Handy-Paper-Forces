using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class WorkOrdersView : UserControl
{
    public WorkOrdersView() : this(null) { }

    public WorkOrdersView(int? projectIdFilter)
    {
        InitializeComponent();
        DataContext = new WorkOrdersViewModel(projectIdFilter);
    }

    private void Grid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => (DataContext as WorkOrdersViewModel)?.Edit();
}
