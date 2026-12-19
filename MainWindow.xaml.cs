using System.Windows;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }
}
