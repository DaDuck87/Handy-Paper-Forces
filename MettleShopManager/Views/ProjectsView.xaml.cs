using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class ProjectsView : UserControl
{
    public ProjectsView()
    {
        InitializeComponent();
        var vm = new ProjectsViewModel();
        DataContext = vm;
        // Money columns are for owners, as in the old app.
        if (!vm.ShowMoney)
            foreach (var c in Grid.Columns.Where(c => c.Header is "Billed" or "Received" or "Spent" or "Profit to date").ToList())
                c.Visibility = System.Windows.Visibility.Collapsed;
        if (!Services.PageAccess.CanSeeProjectPrice)
            foreach (var c in Grid.Columns.Where(c => c.Header is "Contract / estimate"))
                c.Visibility = System.Windows.Visibility.Collapsed;
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is ProjectsViewModel vm && vm.EditCommand.CanExecute(null)) vm.EditCommand.Execute(null);
    }
}
