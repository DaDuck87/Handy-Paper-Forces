using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class Report1099View : UserControl
{
    public Report1099View()
    {
        InitializeComponent();
        DataContext = new Report1099ViewModel();
    }

    private void Print_Click(object sender, System.Windows.RoutedEventArgs e) =>
        MettleShopManager.Services.GridPdf.Export(System.Windows.Window.GetWindow(this), "Subcontractors (1099)",
            (DataContext as MettleShopManager.ViewModels.Report1099ViewModel)?.ThresholdText, (null, RowsGrid));
}
