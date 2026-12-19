using System.Windows;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class HousePartEditWindow : Window
{
    private readonly HousePartEditViewModel _vm;

    public HousePartEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new HousePartEditViewModel(id);
        DataContext = _vm;
        Title = id == null ? "New house part" : "Edit house part";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.PartNumber) || string.IsNullOrWhiteSpace(_vm.Name))
        {
            MessageBox.Show("Part number and name are required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _vm.Save();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
