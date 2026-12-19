using System.Windows;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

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
