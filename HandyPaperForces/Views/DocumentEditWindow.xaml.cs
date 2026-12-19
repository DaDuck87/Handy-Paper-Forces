using System.Windows;
using HandyPaperForces.Models;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class DocumentEditWindow : Window
{
    private readonly DocumentEditViewModel _vm;

    public DocumentEditWindow(DocType type, int? id)
    {
        InitializeComponent();
        _vm = new DocumentEditViewModel(type, id);
        DataContext = _vm;
        Title = $"{type} #{_vm.Number}";
        HeaderText.Text = $"{type} #{_vm.Number}";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.CustomerName))
        {
            MessageBox.Show("Customer name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _vm.Save();
        // Intentionally does not close the window: saving first is what unlocks
        // payments, attachments, signature capture and printing on a brand-new document.
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
