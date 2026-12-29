using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class TimeApprovalsView : UserControl
{
    private readonly TimeApprovalsViewModel _vm = new();

    public TimeApprovalsView()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    private void Waiting_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _vm.Picked = WaitingGrid.SelectedItems.Cast<TimeApprovalRow>().ToList();
        CommandManager.InvalidateRequerySuggested();
    }
}
