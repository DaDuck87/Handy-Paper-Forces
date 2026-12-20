using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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
        DurationBox.Text = task.IsHourly ? task.DurationLabel : task.DurationDays.ToString();
        StartTimeBox.Text = (task.IsHourly ? task.StartMoment.TimeOfDay : ShopCalendar.Open).ToString(@"h\:mm");
        DurationBox.TextChanged += (_, _) => UpdateEnabled();
        HoursBox.Text = task.EstimatedHours == 0 ? "" : task.EstimatedHours.ToString("0.##");
        StartDateBox.SelectedDate = task.StartDate;
        PercentBox.Text = task.PercentComplete.ToString();
        NotesBox.Text = task.Notes;
        KindBox.SelectedIndex = task.IsPhase ? 1 : task.IsMilestone ? 2 : 0;
        CritBox.SelectedIndex = task.CriticalOverride == true ? 1 : task.CriticalOverride == false ? 2 : 0;
        var colors = new List<KeyValuePair<string, string>>
        {
            new("Default (dark blue)", ""), new("Blue", "#0038A8"), new("Orange", "#D94A0B"), new("Green", "#2E9E5B"), new("Purple", "#7A2F9E"),
            new("Red", "#C0392B"), new("Teal", "#0F8A8A"), new("Brown", "#8A5A00"), new("Slate", "#4A4A8A"),
        };
        if (!string.IsNullOrWhiteSpace(task.Color) && colors.All(c => !string.Equals(c.Value, task.Color, StringComparison.OrdinalIgnoreCase)))
            colors.Add(new("Custom " + task.Color, task.Color));
        ColorBox.ItemsSource = colors;
        ColorBox.SelectedValue = colors.FirstOrDefault(c => string.Equals(c.Value, task.Color ?? "", StringComparison.OrdinalIgnoreCase)).Value ?? "";

        StatusBox.ItemsSource = ProjectTask.Statuses;
        StatusBox.SelectedItem = ProjectTask.Statuses.Contains(task.Status) ? task.Status : "Not started";

        try
        {
            using var db = new AppDbContext();
            OwnerBox.ItemsSource = db.Employees.Select(e => e.Name).OrderBy(n => n).ToList();
        }
        catch { /* owner list is a convenience */ }
        OwnerBox.Text = task.Owner;

        DepTypeColumn.ItemsSource = new Dictionary<string, string>
        {
            ["FS"] = "Starts after it finishes", ["SS"] = "Starts when it starts",
            ["FF"] = "Finishes when it finishes", ["SF"] = "Finishes when it starts",
        };
        _depRows = others.Where(t => !t.IsPhase).Select(t =>
        {
            var link = task.Deps.FirstOrDefault(d => d.Task == t);
            return new DepRow { Task = t, Use = link != null, Type = link?.Type ?? "FS", Lag = link?.Lag ?? 0 };
        }).OrderByDescending(r => r.Use).ToList();
        foreach (var r in _depRows) r.Changed += UpdateEnabled;
        DependsOnBox.ItemsSource = _depRows;

        var phases = new List<object> { None };
        phases.AddRange(others.Where(t => t.IsPhase));
        PhaseBox.ItemsSource = phases;
        PhaseBox.SelectedItem = task.Phase != null && phases.Contains(task.Phase) ? task.Phase : None;

        KindBox.SelectionChanged += (_, _) => UpdateEnabled();
        UpdateEnabled();
    }

    private void UpdateEnabled()
    {
        bool phase = KindBox.SelectedIndex == 1, milestone = KindBox.SelectedIndex == 2;
        var hasDependency = _depRows.Any(r => r.Use);
        StartDateBox.IsEnabled = !hasDependency && !phase;
        var hourly = ShopCalendar.TryParseLength(DurationBox.Text, out _, out var hh) && hh > 0;
        StartTimeBox.IsEnabled = !hasDependency && !phase && hourly;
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
        decimal durHours = 0;
        if (!phase && !milestone && !ShopCalendar.TryParseLength(DurationBox.Text, out duration, out durHours))
        {
            MessageBox.Show("Enter a length like 3 (days), 3d, 4h, 1.5h or 90m.", "Invalid length", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        TimeSpan startTime = ShopCalendar.Open;
        if (durHours > 0 && !string.IsNullOrWhiteSpace(StartTimeBox.Text))
        {
            if (DateTime.TryParse(StartTimeBox.Text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var tt)) startTime = tt.TimeOfDay;
            else if (!TimeSpan.TryParse(StartTimeBox.Text, out startTime))
            {
                MessageBox.Show("Enter a start time like 8:00 or 1:30 PM.", "Invalid time", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        // A task can't (directly or through others) wait on itself: that loop makes the schedule
        // impossible to work out and stops the project from saving.
        DependsOnBox.CommitEdit(DataGridEditingUnit.Row, true);
        var links = phase ? new List<DepLink>() : _depRows.Where(r => r.Use).Select(r => new DepLink(r.Task, r.Type, r.Lag)).ToList();
        foreach (var dep in links.Select(l => l.Task))
            if (ProjectEditViewModel.WaitsOn(dep, Result))
            {
                MessageBox.Show($"\"{dep.Name}\" already waits on this task, so this task can't wait on it.",
                    "Depends on", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        if (!int.TryParse(PercentBox.Text, out var pct)) pct = 0;
        decimal.TryParse(HoursBox.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var hours);

        Result.Name = NameBox.Text.Trim();
        Result.IsPhase = phase;
        Result.IsMilestone = milestone;
        if (!phase)
        {
            Result.DurationHours = milestone ? 0 : durHours;
            Result.DurationDays = milestone ? 1 : durHours > 0 ? ProjectTask.DaysFor((StartDateBox.SelectedDate ?? Result.StartDate).Date + startTime, durHours) : duration;
        }
        Result.EstimatedHours = Math.Max(0, hours);
        Result.Status = StatusBox.SelectedItem as string ?? "Not started";
        Result.PercentComplete = Result.Status == "Done" ? 100 : pct;
        if (Result.PercentComplete >= 100 && Result.Status != "Done") Result.Status = "Done";
        Result.Owner = (OwnerBox.Text ?? "").Trim();
        Result.Notes = NotesBox.Text.Trim();
        Result.CriticalOverride = CritBox.SelectedIndex switch { 1 => true, 2 => false, _ => null };
        Result.Color = ColorBox.SelectedValue as string ?? "";
        Result.SetDeps(links);
        Result.Phase = phase ? null : PhaseBox.SelectedItem as ProjectTaskViewModel;
        if (Result.DependsOn == null && !phase && StartDateBox.SelectedDate.HasValue)
            Result.StartDate = StartDateBox.SelectedDate.Value.Date + (durHours > 0 ? startTime : TimeSpan.Zero);
        else if (!phase && durHours <= 0)
            Result.StartDate = Result.StartDate.Date;

        DialogResult = true;
    }

    private List<DepRow> _depRows = new();

    private class DepRow : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public event Action? Changed;
        public ProjectTaskViewModel Task { get; init; } = null!;
        public string Name => Task.Name;
        private bool _use;
        public bool Use { get => _use; set { _use = value; PropertyChanged?.Invoke(this, new(nameof(Use))); Changed?.Invoke(); } }
        private string _type = "FS";
        public string Type { get => _type; set { _type = value; if (!Use) Use = true; } }
        private int _lag;
        public int Lag { get => _lag; set { _lag = value; if (value != 0 && !Use) Use = true; } }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
