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
        // Quick buttons for pages the role can't open are hidden.
        foreach (var b in new[] { ("estimate", "estimates"), ("project", "projects"), ("wo", "workorders"), ("invoice", "invoices"), ("client", "clients"), ("time", "timeclock"), ("settings", "settings") })
            foreach (var btn in FindButtons(this))
                if (btn.Tag as string == b.Item1 && !HandyPaperForces.Services.PageAccess.CanOpen(b.Item2))
                    btn.Visibility = System.Windows.Visibility.Collapsed;
    }

    private static System.Collections.Generic.IEnumerable<Button> FindButtons(System.Windows.DependencyObject root)
    {
        foreach (var child in System.Windows.LogicalTreeHelper.GetChildren(root))
            if (child is System.Windows.DependencyObject d)
            {
                if (d is Button b) yield return b;
                foreach (var x in FindButtons(d)) yield return x;
            }
    }

    private void DueSoon_DoubleClick(object sender, System.Windows.RoutedEventArgs e) => _vm.OpenDueSoon();

    private void Overdue_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.OpenOverdueCommand.Execute(null);
    private void Recent_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.OpenRecent();
}
