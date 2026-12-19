using System.Windows;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class PurchaseOrderEditWindow : Window
{
    private readonly PurchaseOrderEditViewModel _vm;

    public PurchaseOrderEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new PurchaseOrderEditViewModel(id);
        DataContext = _vm;
        Title = $"Purchase Order #{_vm.Number}";
        HeaderText.Text = $"Purchase Order #{_vm.Number}";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _vm.Save();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
