using System.Windows;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class WorkOrderEditWindow : Window
{
    private readonly WorkOrderEditViewModel _vm;
    private bool _saved;

    public WorkOrderEditWindow(int? id, int? presetProjectId, System.DateTime? presetScheduledDate = null)
    {
        InitializeComponent();
        if (!Services.PageAccess.CanSeeLaborCost)
            LaborRatesLine.Visibility = TimeRateColumn.Visibility = TimeCostColumn.Visibility = Visibility.Collapsed;
        if (!Services.PageAccess.CanManageTime) TimeCard.Visibility = Visibility.Collapsed;
        _vm = new WorkOrderEditViewModel(id, presetProjectId);
        if (presetScheduledDate != null) _vm.ScheduledDate = presetScheduledDate;
        DataContext = _vm;
        Title = id == null ? "New work order" : $"Work order WO:{_vm.Number}";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var err = _vm.Save();
        if (err != null)
        {
            MessageBox.Show(err, "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _saved = true;
        Title = $"Work order WO:{_vm.Number}";
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        try { DialogResult = _saved || _vm.IsSaved; }
        catch (System.InvalidOperationException) { Close(); }
    }
}
