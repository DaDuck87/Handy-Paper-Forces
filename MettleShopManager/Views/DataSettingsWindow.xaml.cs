using System.Windows;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class DataSettingsWindow : Window
{
    public DataSettingsWindow()
    {
        InitializeComponent();
        DataContext = new DataSettingsViewModel();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
