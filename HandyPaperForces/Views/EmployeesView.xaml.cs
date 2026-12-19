using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class EmployeesView : UserControl
{
    public EmployeesView()
    {
        InitializeComponent();
        DataContext = new EmployeesViewModel();
    }

    private void Grid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => (DataContext as HandyPaperForces.ViewModels.EmployeesViewModel)?.View();
}
