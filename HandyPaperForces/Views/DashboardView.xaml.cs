using System.Windows.Controls;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class DashboardView : UserControl
{
    private readonly DashboardViewModel _vm = new();
    public DashboardView()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    private void Overdue_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.OpenOverdueCommand.Execute(null);
    private void Recent_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.OpenRecent();
}
