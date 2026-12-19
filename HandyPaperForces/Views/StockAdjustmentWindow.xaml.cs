using System.Windows;
using System.Windows.Controls;

namespace HandyPaperForces.Views;

public partial class StockAdjustmentWindow : Window
{
    public string Type { get; private set; } = "Adjust";
    public decimal QuantityChange { get; private set; }
    public string Reference { get; private set; } = "";
    public string Notes { get; private set; } = "";

    public StockAdjustmentWindow()
    {
        InitializeComponent();
    }

    private void Post_Click(object sender, RoutedEventArgs e)
    {
        if (!decimal.TryParse(QtyBox.Text, out var qty) || qty == 0)
        {
            MessageBox.Show("Enter a non-zero quantity change.", "Invalid quantity", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Type = (TypeBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Adjust";
        QuantityChange = qty;
        Reference = ReferenceBox.Text.Trim();
        Notes = NotesBox.Text.Trim();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
