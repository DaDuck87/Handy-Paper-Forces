using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class ProjectTaskEditWindow : Window
{
    public ProjectTaskViewModel Result { get; }
    private (DateTime? Day, string Time) _origStart;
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
        LockBox.IsChecked = task.LockedDate;
        _origStart = (StartDateBox.SelectedDate, StartTimeBox.Text);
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
        PartsGrid.ItemsSource = _partRows;
        LoadParts(task.Parts);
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
        bool split = _partRows.Count > 0;
        DurationBox.IsEnabled = !milestone && !(phase && _phaseHasTasks) && !split;
        StartDateBox.IsEnabled = !split;
        StartTimeBox.IsEnabled = !milestone && !split;
        SplitPanel.Visibility = phase || milestone ? Visibility.Collapsed : Visibility.Visible;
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

        List<(DateTime Start, decimal Hours)>? parts = null;
        if (!phase && !milestone && _partRows.Count > 0)
        {
            parts = ReadParts();
            if (parts == null) return;
            if (parts.Count < 2) { MessageBox.Show("A split task needs at least 2 parts (or click \"Join back into one block\").", "Split", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        }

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
        else if (parts != null)
            Result.SetParts(ProjectTask.FormatParts(parts));   // start, hours and span follow the parts
        else
        {
            if (Result.IsSplit) Result.SetParts("");             // joined back into one block
            if (StartDateBox.SelectedDate.HasValue)
                Result.StartDate = StartDateBox.SelectedDate.Value.Date + (durHours > 0 ? startTime : TimeSpan.Zero);
            else if (durHours <= 0)
                Result.StartDate = Result.StartDate.Date;
        }

        // A start date or time the user picked stays put; the shop planner works around it.
        Result.LockedDate = !phase && (LockBox.IsChecked == true
            || StartDateBox.SelectedDate?.Date != _origStart.Day?.Date || (StartTimeBox.Text ?? "").Trim() != (_origStart.Time ?? "").Trim());
        FinishTimeWindow.AskIfNeeded(this, Result);
        DialogResult = true;
    }

    private List<DepRow> _depRows = new();

    /// <summary>One part of a task split over days.</summary>
    private sealed class PartRow : ViewModels.ViewModelBase
    {
        private DateTime? _day;
        public DateTime? Day { get => _day; set => Set(ref _day, value); }
        private string _time = "8:00";
        public string Time { get => _time; set => Set(ref _time, value ?? ""); }
        private decimal _hours;
        public decimal Hours { get => _hours; set => Set(ref _hours, value); }
    }
    private readonly System.Collections.ObjectModel.ObservableCollection<PartRow> _partRows = new();

    private void LoadParts(string parts)
    {
        _partRows.Clear();
        foreach (var (start, h) in ProjectTask.ParseParts(parts))
            AddPartRow(new PartRow { Day = start.Date, Time = DateTime.Today.Add(start.TimeOfDay).ToString("h:mm tt"), Hours = h });
        PartsChanged();
    }

    private void AddPartRow(PartRow r)
    {
        r.PropertyChanged += (_, _) => PartsChanged();
        _partRows.Add(r);
    }

    private void PartsChanged()
    {
        bool split = _partRows.Count > 0;
        PartsTotal.Text = split ? $"{_partRows.Count} parts · {_partRows.Sum(p => p.Hours):0.##} hours in total" : "Not split (one block).";
        UpdateEnabled();
    }

    /// <summary>The hours this task takes now (its length in shop hours).</summary>
    private decimal CurrentHours()
    {
        if (_partRows.Count > 0) return _partRows.Sum(p => p.Hours);
        if (ShopCalendar.TryParseLength(DurationBox.Text, out var d, out var h)) return h > 0 ? h : d * ShopCalendar.HoursPerDay;
        return Result.IsHourly ? Result.DurationHours : Result.DurationDays * ShopCalendar.HoursPerDay;
    }

    private void SplitEvenly_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(SplitDaysBox.Text, out var n) || n < 2 || n > 60)
        {
            MessageBox.Show("Enter how many days to split over (2 or more).", "Split", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var t0 = DateTime.TryParse(StartTimeBox.Text, out var tt) ? tt.TimeOfDay : ShopCalendar.Open;
        var start = (StartDateBox.SelectedDate ?? Result.StartDate).Date + t0;
        LoadParts(ProjectTask.SplitEvenly(start, CurrentHours(), n));
    }

    private void AddPart_Click(object sender, RoutedEventArgs e)
    {
        var lastDay = _partRows.Count > 0 && _partRows[^1].Day is DateTime ld ? ld : (StartDateBox.SelectedDate ?? Result.StartDate).Date.AddDays(-1);
        var day = ShopCalendar.NextWorkDay(lastDay.AddDays(1));
        if (_partRows.Count == 0)
            AddPartRow(new PartRow { Day = (StartDateBox.SelectedDate ?? Result.StartDate).Date, Time = string.IsNullOrWhiteSpace(StartTimeBox.Text) ? "8:00" : StartTimeBox.Text, Hours = CurrentHours() });
        else
            AddPartRow(new PartRow { Day = day, Time = DateTime.Today.Add(ShopCalendar.OpenOn(day)).ToString("h:mm tt"), Hours = 1 });
        PartsChanged();
    }

    private void RemovePart_Click(object sender, RoutedEventArgs e)
    {
        if (PartsGrid.SelectedItem is PartRow r) { _partRows.Remove(r); PartsChanged(); }
        else if (_partRows.Count > 0) { _partRows.RemoveAt(_partRows.Count - 1); PartsChanged(); }
    }

    private void JoinParts_Click(object sender, RoutedEventArgs e)
    {
        if (_partRows.Count == 0) return;
        var first = _partRows.Where(p => p.Day != null).OrderBy(p => p.Day).FirstOrDefault();
        var total = _partRows.Sum(p => p.Hours);
        if (first != null) { StartDateBox.SelectedDate = first.Day; StartTimeBox.Text = first.Time; }
        DurationBox.Text = $"{total:0.##}h";
        _partRows.Clear();
        PartsChanged();
    }

    /// <summary>Checks the parts and returns them, or null after showing what to fix.</summary>
    private List<(DateTime Start, decimal Hours)>? ReadParts()
    {
        PartsGrid.CommitEdit(DataGridEditingUnit.Row, true);
        var list = new List<(DateTime, decimal)>();
        foreach (var p in _partRows)
        {
            if (p.Day is not DateTime day) { MessageBox.Show("Every part needs a day.", "Split", MessageBoxButton.OK, MessageBoxImage.Warning); return null; }
            if (!ShopCalendar.IsWorkDay(day)) { MessageBox.Show($"{day:ddd MM/dd} is a day off. Pick a working day for that part.", "Split", MessageBoxButton.OK, MessageBoxImage.Warning); return null; }
            TimeSpan t;
            if (DateTime.TryParse(p.Time, CultureInfo.CurrentCulture, DateTimeStyles.None, out var dt)) t = dt.TimeOfDay;
            else if (!TimeSpan.TryParse(p.Time, out t)) { MessageBox.Show($"Part on {day:MM/dd}: enter a start time like 8:00 or 1:30 PM.", "Split", MessageBoxButton.OK, MessageBoxImage.Warning); return null; }
            var open = ShopCalendar.OpenOn(day); var close = ShopCalendar.CloseOn(day);
            if (t < open || t >= close) { MessageBox.Show($"Part on {day:MM/dd}: start between {DateTime.Today.Add(open):h:mm tt} and {DateTime.Today.Add(close):h:mm tt}.", "Split", MessageBoxButton.OK, MessageBoxImage.Warning); return null; }
            if (p.Hours <= 0) { MessageBox.Show($"Part on {day:MM/dd}: hours must be more than 0.", "Split", MessageBoxButton.OK, MessageBoxImage.Warning); return null; }
            if ((decimal)(close - t).TotalHours < p.Hours) { MessageBox.Show($"Part on {day:MM/dd}: {p.Hours:0.##} h from {DateTime.Today.Add(t):h:mm tt} runs past closing ({DateTime.Today.Add(close):h:mm tt}). Shorten it or add another part.", "Split", MessageBoxButton.OK, MessageBoxImage.Warning); return null; }
            list.Add((day.Date + t, p.Hours));
        }
        list.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        for (int i = 1; i < list.Count; i++)
            if (ShopCalendar.AddWorkHours(list[i - 1].Item1, list[i - 1].Item2) > list[i].Item1)
            { MessageBox.Show($"The parts on {list[i - 1].Item1:MM/dd} and {list[i].Item1:MM/dd} overlap.", "Split", MessageBoxButton.OK, MessageBoxImage.Warning); return null; }
        return list;
    }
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
