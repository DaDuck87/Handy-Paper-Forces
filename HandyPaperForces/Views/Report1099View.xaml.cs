using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class Report1099View : UserControl
{
    public Report1099View()
    {
        InitializeComponent();
        DataContext = new Report1099ViewModel();
    }
}
