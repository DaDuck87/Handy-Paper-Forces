using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class HousePartsView : UserControl
{
    public HousePartsView()
    {
        InitializeComponent();
        DataContext = new HousePartsViewModel();
    }

    private void ImportBom_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Import BOM CSV", Filter = "CSV (*.csv;*.txt)|*.csv;*.txt" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            var msg = MettleShopManager.Services.BomTools.ImportCsv(dlg.FileName);
            System.Windows.MessageBox.Show(msg, "Import BOM CSV", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            (DataContext as MettleShopManager.ViewModels.HousePartsViewModel)?.Reload();
        }
        catch (System.Exception ex) { System.Windows.MessageBox.Show("Could not import: " + ex.Message, "Import BOM CSV"); }
    }
}
