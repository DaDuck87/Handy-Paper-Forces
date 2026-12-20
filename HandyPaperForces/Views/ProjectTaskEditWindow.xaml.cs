using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class ProjectTaskEditWindow : Window
{
    public ProjectTaskViewModel Result { get; }
    private const string None = "(none)";

    public ProjectTaskEditWindow(ProjectTaskViewModel task, IEnumerable<ProjectTaskViewModel> otherTasks)
    {
        InitializeComponent();
        Result = task;
        Title = string.IsNullOrEmpty(task.Name) ? "New task" : "Edit task";
        var others = otherTasks.Where(t => t != task).ToList();

        NameBox.Text = task.Name;
        DurationBox.Text = task.DurationDays.ToString();
        HoursBox.Text = task.EstimatedHours == 0 ? "" : task.EstimatedHours.ToString("0.##");
        StartDateBox.SelectedDate = task.StartDate;
        PercentBox.Text = task.PercentComplete.ToString();
        NotesBox.Text = task.Notes;
        KindBox.SelectedIndex = task.IsPhase ? 1 : task.IsMilestone ? 2 : 0;
        CritBox.SelectedIndex = task.CriticalOverride == true ? 1 : task.CriticalOverride == false ? 2 : 0;

        StatusBox.ItemsSource = ProjectTask.Statuses;
        StatusBox.SelectedItem = ProjectTask.Statuses.Contains(task.Status) ? task.Status : "Not started";

        try
        {
            using var db = new AppDbContext();
            OwnerBox.ItemsSource = db.Employees.Select(e => e.Name).OrderBy(n => n).ToList();
        }
        catch { /* owner list is a convenience */ }
        OwnerBox.Text = task.Owner;

        var deps = new List<object> { None };
        deps.AddRange(others.Where(t => !t.IsPhase));
        DependsOnBox.ItemsSource = deps;
        DependsOnBox.SelectedItem = task.DependsOn != null && deps.Contains(task.DependsOn) ? task.DependsOn : None;

        var phases = new List<object> { None };
        phases.AddRange(others.Where(t => t.IsPhase));
        PhaseBox.ItemsSource = phases;
        PhaseBox.SelectedItem = task.Phase != null && phases.Contains(task.Phase) ? task.Phase : None;

        DependsOnBox.SelectionChanged += (_, _) => UpdateEnabled();
        KindBox.SelectionChanged += (_, _) => UpdateEnabled();
        UpdateEnabled();
    }

    private void UpdateEnabled()
    {
        bool phase = KindBox.SelectedIndex == 1, milestone = KindBox.SelectedIndex == 2;
        var hasDependency = DependsOnBox.SelectedItem is ProjectTaskViewModel;
        StartDateBox.IsEnabled = !hasDependency && !phase;
        DependsOnBox.IsEnabled = !phase;
        PhaseBox.IsEnabled = !phase;
        DurationBox.IsEnabled = !phase && !milestone;
        ComputedNote.Visibility = hasDependency && !phase ? Visibility.Visible : Visibility.Collapsed;
        PhaseNote.Visibility = phase ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            MessageBox.Show("Task name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        bool phase = KindBox.SelectedIndex == 1, milestone = KindBox.SelectedIndex == 2;
        int duration = 1;
        if (!phase && !milestone && (!int.TryParse(DurationBox.Text, out duration) || duration < 1))
        {
            MessageBox.Show("Duration must be a whole number of days (1 or more).", "Invalid duration", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        // A task can't (directly or through others) wait on itself: that loop makes the schedule
        // impossible to work out and stops the project from saving.
        if (!phase && DependsOnBox.SelectedItem is ProjectTaskViewModel dep)
        {
            var seen = new HashSet<ProjectTaskViewModel>();
            for (var cur = dep; cur != null && seen.Add(cur); cur = cur.DependsOn)
                if (cur == Result)
                {
                    MessageBox.Show($"\"{dep.Name}\" already waits on this task, so this task can't wait on it.",
                        "Depends on", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
        }
        if (!int.TryParse(PercentBox.Text, out var pct)) pct = 0;
        decimal.TryParse(HoursBox.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var hours);

        Result.Name = NameBox.Text.Trim();
        Result.IsPhase = phase;
        Result.IsMilestone = milestone;
        if (!phase) Result.DurationDays = milestone ? 1 : duration;
        Result.EstimatedHours = Math.Max(0, hours);
        Result.Status = StatusBox.SelectedItem as string ?? "Not started";
        Result.PercentComplete = Result.Status == "Done" ? 100 : pct;
        if (Result.PercentComplete >= 100 && Result.Status != "Done") Result.Status = "Done";
        Result.Owner = (OwnerBox.Text ?? "").Trim();
        Result.Notes = NotesBox.Text.Trim();
        Result.CriticalOverride = CritBox.SelectedIndex switch { 1 => true, 2 => false, _ => null };
        Result.DependsOn = phase ? null : DependsOnBox.SelectedItem as ProjectTaskViewModel;
        Result.Phase = phase ? null : PhaseBox.SelectedItem as ProjectTaskViewModel;
        if (Result.DependsOn == null && !phase && StartDateBox.SelectedDate.HasValue)
            Result.StartDate = StartDateBox.SelectedDate.Value;

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
