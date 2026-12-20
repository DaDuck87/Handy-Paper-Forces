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
        NewEmployeeButton.Visibility = HandyPaperForces.Services.CurrentSession.IsAdmin ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    }

    private void Quick_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        if (System.Windows.Application.Current.MainWindow?.DataContext is not MainViewModel main) return;
        switch ((sender as System.Windows.FrameworkElement)?.Tag as string)
        {
            case "estimate": main.NewEstimateCommand.Execute(null); break;
            case "invoice": main.NewInvoiceCommand.Execute(null); break;
            case "wo": main.NewWorkOrderCommand.Execute(null); break;
            case "project": main.NewProjectCommand.Execute(null); break;
            case "client": main.NewClientCommand.Execute(null); break;
            case "employee": main.NewEmployeeCommand.Execute(null); break;
            case "time": main.ShowTimeClockCommand.Execute(null); break;
            case "settings": main.ShowSettingsCommand.Execute(null); break;
        }
    }

    private void DueSoon_DoubleClick(object sender, System.Windows.RoutedEventArgs e) => _vm.OpenDueSoon();

    private void Overdue_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.OpenOverdueCommand.Execute(null);
    private void Recent_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.OpenRecent();
}
