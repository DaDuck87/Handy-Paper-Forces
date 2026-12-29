using System.Windows;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class PartEditWindow : Window
{
    private readonly PartEditViewModel _vm;

    public PartEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new PartEditViewModel(id);
        DataContext = _vm;
        Title = id == null ? "New part" : "Edit part";
        Docs.Bind(_vm.SavedId, null, _vm.Revision);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Validate() is string err)
        {
            MessageBox.Show(err, "Part", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!_vm.Save()) return;
        Docs.Bind(_vm.SavedId, null, _vm.Revision);
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        try { DialogResult = true; }
        catch (System.InvalidOperationException) { Close(); }
    }
}
