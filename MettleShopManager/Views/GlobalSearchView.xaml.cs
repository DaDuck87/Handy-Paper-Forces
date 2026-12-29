using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class GlobalSearchView : UserControl
{
    private readonly GlobalSearchViewModel _vm;

    public GlobalSearchView()
    {
        InitializeComponent();
        _vm = new GlobalSearchViewModel();
        DataContext = _vm;
        SearchBox.Focus();
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) _vm.Search();
    }
}
