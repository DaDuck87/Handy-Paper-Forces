using System.Collections.Generic;
using System.Linq;
using System.Windows;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class ProjectTaskEditWindow : Window
{
    public ProjectTaskViewModel Result { get; }

    public ProjectTaskEditWindow(ProjectTaskViewModel task, IEnumerable<ProjectTaskViewModel> otherTasks)
    {
        InitializeComponent();
        Result = task;
        Title = string.IsNullOrEmpty(task.Name) ? "New task" : "Edit task";

        NameBox.Text = task.Name;
        DurationBox.Text = task.DurationDays.ToString();
        StartDateBox.SelectedDate = task.StartDate;

        var options = new List<ProjectTaskViewModel?> { null };
        options.AddRange(otherTasks.Where(t => t != task));
        DependsOnBox.ItemsSource = options;
        DependsOnBox.SelectedItem = task.DependsOn;

        DependsOnBox.SelectionChanged += (_, _) => UpdateStartDateEnabled();
        UpdateStartDateEnabled();
    }

    private void UpdateStartDateEnabled()
    {
        var hasDependency = DependsOnBox.SelectedItem is ProjectTaskViewModel;
        StartDateBox.IsEnabled = !hasDependency;
        ComputedNote.Visibility = hasDependency ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            MessageBox.Show("Task name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!int.TryParse(DurationBox.Text, out var duration) || duration < 1)
        {
            MessageBox.Show("Duration must be a whole number of days (1 or more).", "Invalid duration", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Result.Name = NameBox.Text.Trim();
        Result.DurationDays = duration;
        Result.DependsOn = DependsOnBox.SelectedItem as ProjectTaskViewModel;
        if (Result.DependsOn == null && StartDateBox.SelectedDate.HasValue)
            Result.StartDate = StartDateBox.SelectedDate.Value;

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
