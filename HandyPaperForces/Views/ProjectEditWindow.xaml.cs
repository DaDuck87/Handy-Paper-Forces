using System.Windows;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class ProjectEditWindow : Window
{
    private readonly ProjectEditViewModel _vm;

    public ProjectEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new ProjectEditViewModel(id);
        DataContext = _vm;
        Title = id == null ? "New project" : $"Project: {_vm.Name}";
        HeaderText.Text = id == null ? "New project" : _vm.Name;

        _vm.TasksChanged += () => Gantt.Render(_vm.Tasks);
        Gantt.Render(_vm.Tasks);

        if (_vm.IsSaved)
            WorkOrdersHost.Content = new WorkOrdersView(_vm.SavedProjectId);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Name))
        {
            MessageBox.Show("Project name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _vm.Save();
        HeaderText.Text = _vm.Name;
        Title = $"Project: {_vm.Name}";

        if (WorkOrdersHost.Content == null && _vm.IsSaved)
            WorkOrdersHost.Content = new WorkOrdersView(_vm.SavedProjectId);
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }
}
