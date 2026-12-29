using System.Windows;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class FabricationComponentEditWindow : Window
{
    private readonly FabricationComponentEditViewModel _vm;

    public FabricationComponentEditWindow(FabricationComponent component)
    {
        InitializeComponent();
        _vm = new FabricationComponentEditViewModel(component);
        DataContext = _vm;
        Title = component.Id == 0 ? "New component" : "Edit component";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Name))
        {
            MessageBox.Show("Component name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (_vm.Problem() is string problem)
        {
            MessageBox.Show(problem, "Steps", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _vm.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
