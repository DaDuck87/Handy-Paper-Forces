using System.Windows;
using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class RfqEditWindow : Window
{
    private readonly RfqEditViewModel _vm;

    public RfqEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new RfqEditViewModel(id);
        DataContext = _vm;
        VendorStatusColumn.ItemsSource = _vm.VendorStatusOptions;
        _vm.CommitGridEdits = () => { VendorGrid.CommitEdit(DataGridEditingUnit.Row, true); };
        Title = id == null ? "New RFQ" : $"RFQ #{_vm.Number}";
    }

    private void VendorGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        // Refresh the "lowest quote" summary once the edit has been committed.
        Dispatcher.BeginInvoke(new System.Action(() => _vm.RefreshSummary()), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ItemsGrid.CommitEdit(DataGridEditingUnit.Row, true);
        VendorGrid.CommitEdit(DataGridEditingUnit.Row, true);
        _vm.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = _vm.PurchaseOrderNumber != null ? true : false;
}
