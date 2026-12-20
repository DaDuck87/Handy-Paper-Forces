using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
        UpdateTitle();

        _vm.TasksChanged += () => Gantt.Render(_vm.Tasks);
        _vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ProjectEditViewModel.Finance)) RefreshMoney(); };
        Gantt.Render(_vm.Tasks);
        RefreshMoney();

        if (_vm.IsSaved)
            WorkOrdersHost.Content = new WorkOrdersView(_vm.SavedProjectId);
    }

    private void UpdateTitle()
    {
        var label = _vm.IsSaved ? $"#{_vm.Number} {_vm.Name}" : "New project";
        HeaderText.Text = label;
        Title = _vm.IsSaved ? $"Project: {label}" : "New project";
    }

    private void RefreshMoney()
    {
        Money.Show(_vm.Finance, _vm.Name);
        var f = _vm.Finance;
        CrewGrid.ItemsSource = f?.Crew.OrderByDescending(c => c.Date).ToList();
        CrewTotalsGrid.ItemsSource = f?.Crew.GroupBy(c => c.Employee)
            .Select(g => new Services.CrewTotalRow { Employee = g.Key, Hours = g.Sum(x => x.Hours), Cost = g.Sum(x => x.Cost) })
            .OrderByDescending(r => r.Hours).ToList();
        if (f != null)
            CrewSummary.Text = $"{f.LaborHours:0.##} hours · {f.LaborCost:C} labor cost. Time-clock hours on this project and its work orders, costed at the job labor rates (Settings > General).";
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != Tabs) return;
        if (Tabs.SelectedIndex >= 1 && _vm.IsSaved) _vm.RefreshFinance();
    }

    private void Tasks_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.EditTaskCommand.CanExecute(null)) _vm.EditTaskCommand.Execute(null);
    }

    private bool Validate()
    {
        if (string.IsNullOrWhiteSpace(_vm.Name))
        {
            MessageBox.Show("Project name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        return true;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!Validate()) return;
        _vm.Save();
        UpdateTitle();

        if (WorkOrdersHost.Content == null && _vm.IsSaved)
            WorkOrdersHost.Content = new WorkOrdersView(_vm.SavedProjectId);
    }

    private void GanttPdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = Gantt.ExportPdf(string.IsNullOrWhiteSpace(_vm.Name) ? "Project schedule" : $"#{_vm.Number} {_vm.Name}",
                $"Schedule as of {DateTime.Today:MM/dd/yyyy}" + (_vm.SelectedClient != null ? $" · {_vm.SelectedClient.Name}" : ""));
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Couldn't make the PDF: " + ex.Message, "Gantt PDF", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = Data.AppDbContext.JobFolder(_vm.SelectedClient?.Name ?? "(no client)", string.IsNullOrWhiteSpace(_vm.Name) ? null : _vm.Name);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show("Could not open the folder: " + ex.Message, "Documents folder"); }
    }

    private void GanttPrint_Click(object sender, RoutedEventArgs e) => Gantt.Print(_vm.Name);

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        try { DialogResult = true; }
        catch (InvalidOperationException) { Close(); }
    }
}
