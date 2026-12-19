using System.Windows;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class WorkOrderEditWindow : Window
{
    private readonly WorkOrderEditViewModel _vm;

    public WorkOrderEditWindow(int? id, int? presetProjectId, System.DateTime? presetScheduledDate = null)
    {
        InitializeComponent();
        _vm = new WorkOrderEditViewModel(id, presetProjectId);
        if (presetScheduledDate != null) _vm.ScheduledDate = presetScheduledDate;
        DataContext = _vm;
        Title = id == null ? "New work order" : $"Work order #{_vm.Number}";
    }

    private void ClearProject_Click(object sender, RoutedEventArgs e)
    {
        _vm.SelectedProject = null;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Job))
        {
            MessageBox.Show("Job title is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _vm.Save();
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
