using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class DocumentEditWindow : Window
{
    private readonly DocumentEditViewModel _vm;

    public DocumentEditWindow(DocType type, int? id, int? presetClientId = null)
    {
        InitializeComponent();
        _vm = new DocumentEditViewModel(type, id, presetClientId);
        DataContext = _vm;
        Title = $"{MettleShopManager.Data.DocNumbers.Title(type, _vm.Number)}";
        HeaderText.Text = $"{MettleShopManager.Data.DocNumbers.Title(type, _vm.Number)}";

        // Line categories from the original app, plus any custom ones already on this document.
        var cats = new System.Collections.Generic.List<string> { "Labor / Service", "Material", "Expense" };
        foreach (var it in _vm.Items)
            if (!string.IsNullOrWhiteSpace(it.Category) && !cats.Contains(it.Category)) cats.Add(it.Category);
        CategoryColumn.ItemsSource = cats;

        _vm.Converted += msg => MessageBox.Show(msg, "Converted", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void AddLine(string category)
    {
        var item = new DocItemEditViewModel { Category = category, Qty = 1 };
        _vm.Items.Add(item);
        _vm.SelectedItem = item;
    }

    private void AddLabor_Click(object sender, RoutedEventArgs e) => AddLine("Labor / Service");
    private void AddMaterial_Click(object sender, RoutedEventArgs e) => AddLine("Material");
    private void AddExpense_Click(object sender, RoutedEventArgs e) => AddLine("Expense");

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.CustomerName))
        {
            MessageBox.Show("Customer name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!_vm.Save()) return;
        // Intentionally does not close the window: saving first is what unlocks
        // payments, attachments, signature capture and printing on a brand-new document.
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        try { DialogResult = true; }
        catch (System.InvalidOperationException) { Close(); } // opened with Show(), not ShowDialog()
    }
}
