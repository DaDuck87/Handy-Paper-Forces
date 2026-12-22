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
        _all = others.Append(task).ToList();
        _phaseHasTasks = task.IsPhase && others.Any(t => t.Phase == task && !t.IsPhase);

        NameBox.Text = task.Name;
        DurationBox.Text = task.IsHourly ? task.DurationLabel : task.DurationDays.ToString();
        StartTimeBox.Text = task.StartTimeText;
        DurationBox.TextChanged += (_, _) => UpdateEnabled();
        HoursBox.Text = task.EstimatedHours == 0 ? "" : task.EstimatedHours.ToString("0.##");
        StartDateBox.SelectedDate = _phaseHasTasks && task.PhaseFirstStart is DateTime pf ? pf.Date : task.StartDate.Date;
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

        // Tasks that already wait on this one (directly or down the chain) can't be picked -- that would be a loop.
        _depRows = others.Where(t => !t.IsPhase && !ProjectEditViewModel.WaitsOn(t, task)).Select(t =>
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
        StartDateBox.IsEnabled = true;
        var hourly = ShopCalendar.TryParseLength(DurationBox.Text, out _, out var hh) && hh > 0;
        StartTimeBox.IsEnabled = !milestone;
        DependsOnBox.IsEnabled = !phase;
        PhaseBox.IsEnabled = !phase;
        DurationBox.IsEnabled = !milestone && !(phase && _phaseHasTasks);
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
        bool phaseWithTasks = phase && _phaseHasTasks;
        bool lengthEditable = !milestone && !phaseWithTasks;
        if (lengthEditable && !ShopCalendar.TryParseLength(DurationBox.Text, out duration, out durHours))
        {
            MessageBox.Show("Enter a length like 3 (days), 3d, 4h, 1.5h or 90m.", "Invalid length", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        TimeSpan startTime = ShopCalendar.Open;
        if (!milestone && !string.IsNullOrWhiteSpace(StartTimeBox.Text))
        {
            if (DateTime.TryParse(StartTimeBox.Text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var tt)) startTime = tt.TimeOfDay;
            else if (!TimeSpan.TryParse(StartTimeBox.Text, out startTime))
            {
                MessageBox.Show("Enter a start time like 8:00 or 1:30 PM.", "Invalid time", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        var onDay = StartDateBox.SelectedDate ?? DateTime.Today;
        if (!milestone && ShopCalendar.IsWorkDay(onDay) && (startTime < ShopCalendar.OpenOn(onDay) || startTime >= ShopCalendar.CloseOn(onDay)))
        {
            MessageBox.Show($"Pick a start time during shop hours on {onDay:MM/dd} ({DateTime.Today.Add(ShopCalendar.OpenOn(onDay)):h:mm tt} - {DateTime.Today.Add(ShopCalendar.CloseOn(onDay)):h:mm tt}). Shop hours, days off and short days are set in Settings.",
                "Start time", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        // A start time other than opening time on a task measured in days: the task is measured in
        // hours from then on (1 day = one shop day of hours), so it can start partway through the day.
        if (lengthEditable && durHours <= 0 && startTime != ShopCalendar.Open)
            durHours = duration * ShopCalendar.HoursPerDay;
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
        var pctText = (PercentBox.Text ?? "").Trim().TrimEnd('%').Trim();
        if (pctText.Length == 0) pctText = "0";
        if (!decimal.TryParse(pctText, NumberStyles.Number, CultureInfo.CurrentCulture, out var pctDec) || pctDec < 0 || pctDec > 100)
        {
            MessageBox.Show("Enter % complete as a number from 0 to 100.", "% complete", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var pct = (int)Math.Round(pctDec, MidpointRounding.AwayFromZero);
        decimal.TryParse(HoursBox.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var hours);

        Result.Name = NameBox.Text.Trim();
        Result.IsPhase = phase;
        Result.IsMilestone = milestone;
        if (!phaseWithTasks)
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
        if (phaseWithTasks)
        {
            // Moving a phase moves the tasks in it (and a new time goes to its first task).
            var first = Result.PhaseFirstStart ?? Result.StartMoment;
            var wanted = (StartDateBox.SelectedDate ?? first).Date + startTime;
            if (wanted != first) ScheduleMath.MovePhase(_all, Result, wanted);
        }
        else if (StartDateBox.SelectedDate.HasValue)
            Result.StartDate = StartDateBox.SelectedDate.Value.Date + (durHours > 0 ? startTime : TimeSpan.Zero);
        else if (durHours <= 0)
            Result.StartDate = Result.StartDate.Date;

        DialogResult = true;
    }

    private List<DepRow> _depRows = new();
    private readonly List<ProjectTaskViewModel> _all;
    private readonly bool _phaseHasTasks;

    private class DepRow : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public event Action? Changed;
        public ProjectTaskViewModel Task { get; init; } = null!;
        public string Name => Task.Name;
        private static readonly Dictionary<string, string> TypeNames = new()
        {
            ["FS"] = "Starts after it finishes", ["SS"] = "Starts when it starts",
            ["FF"] = "Finishes when it finishes", ["SF"] = "Finishes when it starts",
        };
        public Dictionary<string, string> Types => TypeNames;
        private bool _use;
        public bool Use { get => _use; set { _use = value; PropertyChanged?.Invoke(this, new(nameof(Use))); Changed?.Invoke(); } }
        private string _type = "FS";
        // Changing a row's link type or lag ticks it. Only a real change counts: the grid writes the
        // current value back as rows scroll into view, and that used to tick every row it showed
        // (which then made "already waits on this task" errors).
        public string Type { get => _type; set { if (value == null || value == _type) return; _type = value; if (!Use) Use = true; } }
        private int _lag;
        public int Lag { get => _lag; set { if (value == _lag) return; _lag = value; if (value != 0 && !Use) Use = true; } }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
