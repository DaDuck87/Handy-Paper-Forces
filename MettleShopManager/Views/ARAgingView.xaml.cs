using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class ARAgingView : UserControl
{
    public ARAgingView()
    {
        InitializeComponent();
        DataContext = new ARAgingViewModel();
    }

    private void Print_Click(object sender, System.Windows.RoutedEventArgs e) =>
        MettleShopManager.Services.GridPdf.Export(System.Windows.Window.GetWindow(this), "Accounts Receivable Aging", $"As of {System.DateTime.Today:MM/dd/yyyy}",
            (null, BucketGrid), ("Outstanding receivables", InvoiceGrid));
}
