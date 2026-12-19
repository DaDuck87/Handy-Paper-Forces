using System.Windows;
using HandyPaperForces.Models;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class RfiEditWindow : Window
{
    private readonly RfiEditViewModel _vm;

    public RfiEditWindow(Rfi rfi)
    {
        InitializeComponent();
        _vm = new RfiEditViewModel(rfi);
        DataContext = _vm;
        Title = rfi.Id == 0 ? "New RFI" : $"RFI #{_vm.Model.Number}";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Model.Subject))
        {
            MessageBox.Show("Subject is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _vm.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
