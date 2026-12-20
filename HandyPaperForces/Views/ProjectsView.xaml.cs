using System.Windows.Controls;
using System.Windows.Input;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class ProjectsView : UserControl
{
    public ProjectsView()
    {
        InitializeComponent();
        DataContext = new ProjectsViewModel();
    }

    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is ProjectsViewModel vm && vm.EditCommand.CanExecute(null)) vm.EditCommand.Execute(null);
    }
}
