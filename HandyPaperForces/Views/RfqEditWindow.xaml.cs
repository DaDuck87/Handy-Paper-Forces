using System.Linq;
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
        Title = id == null ? "New RFQ" : $"RFQ:{_vm.Number}";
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
        if (_vm.Save() == 0) return;
        DialogResult = true;
    }

    private void Pdf_Click(object sender, RoutedEventArgs e) => MakePdf(false);
    private void PdfEmail_Click(object sender, RoutedEventArgs e) => MakePdf(true);

    private void MakePdf(bool email)
    {
        ItemsGrid.CommitEdit(DataGridEditingUnit.Row, true);
        VendorGrid.CommitEdit(DataGridEditingUnit.Row, true);
        var id = _vm.Save();
        if (id == 0) return;
        try
        {
            var path = HandyPaperForces.Services.RfqRfiPdfBuilder.GenerateRfq(id);
            if (email)
            {
                using var db = new HandyPaperForces.Data.AppDbContext();
                var co = db.Companies.Find(1);
                var to = string.Join(",", _vm.Vendors.Select(v => v.Email).Where(x => !string.IsNullOrWhiteSpace(x)));
                var proj = _vm.SelectedProject?.Name;
                HandyPaperForces.Services.RfqRfiPdfBuilder.Email(to, $"{co?.Name} Request for Quotation RFQ:{_vm.Number}",
                    $"Hello,\n\nAttached is Request for Quotation RFQ:{_vm.Number}{(string.IsNullOrWhiteSpace(proj) ? "" : $" for {proj}")}.\n\nThank you,\n{co?.Name}\n{co?.Phone}", path);
            }
            else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (System.Exception ex) { MessageBox.Show(this, "Couldn't make the PDF: " + ex.Message, "RFQ PDF", MessageBoxButton.OK, MessageBoxImage.Warning); }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = _vm.PurchaseOrderNumber != null ? true : false;
}
