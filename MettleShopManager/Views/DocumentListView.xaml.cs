using System.Windows.Controls;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class DocumentListView : UserControl
{
    private readonly DocumentListViewModel _vm;

    public DocumentListView(DocType type)
    {
        InitializeComponent();
        _vm = new DocumentListViewModel(type);
        DataContext = _vm;
    }

    private void Grid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.Edit();

    // Parameterless constructor required by the XAML designer/compiler; not used at runtime.
    public DocumentListView() : this(DocType.Invoice)
    {
    }
}
