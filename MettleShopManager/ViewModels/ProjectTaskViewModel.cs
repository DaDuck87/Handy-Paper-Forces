using System.Linq;
using System;

namespace MettleShopManager.ViewModels;

public class ProjectTaskViewModel : ViewModelBase
{
    public int Id { get; set; }

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private DateTime _startDate = DateTime.Today;
    public DateTime StartDate
    {
        get => _startDate;
        set
        {
            var old = _startDate;
            if (!Set(ref _startDate, value)) return;
            // A split task moves as a whole: its parts shift by the same number of working days.
            if (IsSplit && old.Date != value.Date) _parts = MettleShopManager.Models.ProjectTask.ShiftParts(_parts, old, value);
            DatesChanged();
        }
    }

    private string _parts = "";
    /// <summary>Parts of a task split over several days ("" = one block). Use <see cref="SetParts"/> to change them.</summary>
    public string Parts => _parts;
    public bool IsSplit => MettleShopManager.Models.ProjectTask.ParseParts(_parts).Count > 0;

    /// <summary>Sets (or clears) the parts; the task's start, hours and day span follow them.</summary>
    public void SetParts(string? parts)
    {
        var ps = MettleShopManager.Models.ProjectTask.ParseParts(parts);
        _parts = MettleShopManager.Models.ProjectTask.FormatParts(ps);
        if (ps.Count > 0)
        {
            _startDate = ps[0].Start;
            _durationHours = ps.Sum(p => p.Hours);
            var last = ps[^1].Start.Date;
            _durationDays = Math.Max(1, MettleShopManager.Models.ShopCalendar.WorkDaysSpanned(ps[0].Start.Date, last));
        }
        OnPropertyChanged(nameof(Parts));
        OnPropertyChanged(nameof(IsSplit));
        OnPropertyChanged(nameof(StartDate));
        OnPropertyChanged(nameof(DurationDays));
        OnPropertyChanged(nameof(DurationHours));
        DatesChanged();
    }

    private int _durationDays = 1;
    public int DurationDays { get => _durationDays; set { if (Set(ref _durationDays, value)) DatesChanged(); } }

    private decimal _durationHours;
    /// <summary>Shop hours for tasks measured in hours/minutes (0 = whole-day task).</summary>
    public decimal DurationHours { get => _durationHours; set { if (Set(ref _durationHours, value)) DatesChanged(); } }
    public bool IsHourly => DurationHours > 0;
    public string DurationLabel => MettleShopManager.Models.ShopCalendar.FormatLength(DurationDays, DurationHours);
    public DateTime StartMoment => MettleShopManager.Models.ProjectTask.Span(StartDate, DurationDays, DurationHours, _parts).start;
    public DateTime EndMoment => MettleShopManager.Models.ProjectTask.Span(StartDate, DurationDays, DurationHours, _parts).end;
    public string StartLabel => IsHourly ? StartMoment.ToString("MM/dd/yyyy h:mm tt") : StartDate.ToString("MM/dd/yyyy");
    public string EndLabel => IsHourly ? EndMoment.ToString("MM/dd/yyyy h:mm tt") : EndDate.ToString("MM/dd/yyyy");
    private int _sortOrder;
    public int SortOrder { get => _sortOrder; set => Set(ref _sortOrder, value); }

    /// <summary>Start day for the task list's date box (keeps an hour task's start time).</summary>
    public DateTime? StartDay
    {
        get => StartDate.Date;
        set
        {
            if (value is not DateTime d || d.Date == StartDate.Date) return;
            if (IsPhase && PhaseHasTasks && PhaseMoveRequested != null) { PhaseMoveRequested(this, d.Date + (PhaseFirstStart ?? StartMoment).TimeOfDay); return; }
            StartDate = d.Date + StartDate.TimeOfDay;
            if (!IsPhase) LockedDate = true;   // a date the user picked stays (the shop planner works around it)
        }
    }

    /// <summary>Set by the schedule: this phase has tasks in it (its dates then come from them, and
    /// moving it moves them).</summary>
    public bool PhaseHasTasks { get => _phaseHasTasks; set { if (Set(ref _phaseHasTasks, value)) OnPropertyChanged(nameof(CanEditLength)); } }
    private bool _phaseHasTasks;
    /// <summary>When the first task in this phase starts (set by the schedule).</summary>
    public DateTime? PhaseFirstStart { get => _phaseFirstStart; set { if (Set(ref _phaseFirstStart, value)) OnPropertyChanged(nameof(StartTimeText)); } }
    private DateTime? _phaseFirstStart;
    /// <summary>A phase with tasks asks to be moved (to this start); the project moves its tasks with it.</summary>
    public event Action<ProjectTaskViewModel, DateTime>? PhaseMoveRequested;
    public bool CanEditLength => !IsMilestone && !(IsPhase && PhaseHasTasks) && !IsSplit;

    /// <summary>Start time for the task list ("8:00", "1:30 PM"). Day tasks show opening time; a different
    /// time turns the task into an hour task (one shop day per day) so it can start partway through a day.</summary>
    public string StartTimeText
    {
        get => (IsPhase && PhaseHasTasks && PhaseFirstStart is DateTime f ? f.TimeOfDay
                : IsHourly ? StartMoment.TimeOfDay : MettleShopManager.Models.ShopCalendar.Open).ToString(@"h\:mm");
        set
        {
            var txt = (value ?? "").Trim();
            if (txt.Length == 0 || IsMilestone || IsSplit) { OnPropertyChanged(nameof(StartTimeText)); return; }
            TimeSpan t;
            if (DateTime.TryParse(txt, System.Globalization.CultureInfo.CurrentCulture, System.Globalization.DateTimeStyles.None, out var dt)) t = dt.TimeOfDay;
            else if (!TimeSpan.TryParse(txt, out t)) throw new FormatException("Enter a start time like 8:00 or 1:30 PM.");
            var open = MettleShopManager.Models.ShopCalendar.OpenOn(StartDate); var close = MettleShopManager.Models.ShopCalendar.CloseOn(StartDate);
            if (t < open || t >= close) throw new FormatException($"Pick a time during shop hours ({DateTime.Today.Add(open):h:mm tt} - {DateTime.Today.Add(close):h:mm tt}).");
            if (IsPhase && PhaseHasTasks)
            {
                var first = PhaseFirstStart ?? StartMoment;
                if (t != first.TimeOfDay) PhaseMoveRequested?.Invoke(this, first.Date + t);
                return;
            }
            if (!IsHourly)
            {
                if (t == open) return;
                DurationHours = DurationDays * MettleShopManager.Models.ShopCalendar.HoursPerDay;
            }
            StartDate = StartDate.Date + t;
            DurationDays = MettleShopManager.Models.ProjectTask.DaysFor(StartDate, DurationHours);
            if (!IsPhase) LockedDate = true;
        }
    }

    /// <summary>Length for the task list: 3 or 3d = days, 4h = hours, 90m = minutes.</summary>
    public string LengthText
    {
        get => DurationLabel;
        set
        {
            if (!CanEditLength) { OnPropertyChanged(nameof(LengthText)); return; }
            if (!MettleShopManager.Models.ShopCalendar.TryParseLength(value, out var days, out var hours))
                throw new FormatException("Enter a length like 3 (days), 3d, 4h, 1.5h or 90m.");
            if (hours > 0)
            {
                if (!IsHourly) StartDate = StartDate.Date + MettleShopManager.Models.ShopCalendar.Open;
                DurationHours = hours;
                DurationDays = MettleShopManager.Models.ProjectTask.DaysFor(StartDate, hours);
            }
            else
            {
                DurationHours = 0;
                StartDate = StartDate.Date;
                DurationDays = Math.Max(1, days);
            }
        }
    }

    private void DatesChanged()
    {
        OnPropertyChanged(nameof(StartDay));
        OnPropertyChanged(nameof(StartTimeText));
        OnPropertyChanged(nameof(LengthText));
        OnPropertyChanged(nameof(DurationLabel));
        OnPropertyChanged(nameof(StartLabel));
        OnPropertyChanged(nameof(EndLabel));
        OnPropertyChanged(nameof(EndDate));
        OnPropertyChanged(nameof(IsLate));
        OnPropertyChanged(nameof(BaselineLabel));
    }

    /// <summary>Dependencies: which tasks this one waits on, how (FS/SS/FF/SF) and with what lag.</summary>
    public System.Collections.Generic.List<DepLink> Deps { get; } = new();

    /// <summary>The first predecessor. Setting it replaces all dependencies with one finish-to-start link.</summary>
    public ProjectTaskViewModel? DependsOn
    {
        get => Deps.FirstOrDefault()?.Task;
        set { Deps.Clear(); if (value != null && value != this) Deps.Add(new DepLink(value, "FS", 0)); NotifyDeps(); }
    }
    public System.Collections.Generic.IEnumerable<ProjectTaskViewModel> Predecessors => Deps.Select(d => d.Task);
    public void SetDeps(System.Collections.Generic.IEnumerable<DepLink> deps)
    {
        Deps.Clear();
        foreach (var d in deps) if (d.Task != this && Deps.All(x => x.Task != d.Task)) Deps.Add(d);
        NotifyDeps();
    }
    public void RemovePredecessor(ProjectTaskViewModel p) { Deps.RemoveAll(d => d.Task == p); NotifyDeps(); }
    private void NotifyDeps() { OnPropertyChanged(nameof(DependsOn)); OnPropertyChanged(nameof(DependsOnLabel)); }

    public DateTime EndDate => IsHourly ? EndMoment.Date : MettleShopManager.Models.ShopCalendar.EndDate(StartDate, DurationDays);

    /// <summary>Set when the task came from an assembly added to the project.</summary>
    public ProjectAssemblyItem? FromAssembly { get; set; }
    /// <summary>The part on this project this task was made for, and the library part/step/pieces it came from.</summary>
    public ProjectComponentItem? FromComponent { get; set; }
    public int? SourceComponentId { get; set; }
    public string SourceStep { get; set; } = "";
    public decimal SourcePieces { get; set; }
    public string AssemblyLabel => FromAssembly?.ToString() ?? "";

    private bool _isPhase;
    public bool IsPhase { get => _isPhase; set { Set(ref _isPhase, value); OnPropertyChanged(nameof(KindLabel)); OnPropertyChanged(nameof(CanEditDates)); } }
    /// <summary>Phases take their dates from the tasks in them.</summary>
    public bool CanEditDates => true;
    private bool _isMilestone;
    public bool IsMilestone { get => _isMilestone; set { Set(ref _isMilestone, value); OnPropertyChanged(nameof(KindLabel)); OnPropertyChanged(nameof(CanEditLength)); } }
    private ProjectTaskViewModel? _phase;
    public ProjectTaskViewModel? Phase { get => _phase; set { Set(ref _phase, value); OnPropertyChanged(nameof(PhaseLabel)); } }
    private int _percent;
    public int PercentComplete { get => _percent; set { Set(ref _percent, Math.Clamp(value, 0, 100)); OnPropertyChanged(nameof(IsLate)); } }
    private string _owner = "";
    public string Owner { get => _owner; set => Set(ref _owner, value); }
    private string _status = "Not started";
    public string Status { get => _status; set { Set(ref _status, value); OnPropertyChanged(nameof(IsLate)); } }
    /// <summary>Keep this task's date: the shop planner works around it instead of moving it.</summary>
    public bool LockedDate { get => _locked; set => Set(ref _locked, value); }
    private bool _locked;
    /// <summary>When the task actually finished (asked when it's marked done).</summary>
    public DateTime? ActualFinish { get => _actualFinish; set => Set(ref _actualFinish, value); }
    private DateTime? _actualFinish;
    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }
    private decimal _hours;
    public decimal EstimatedHours { get => _hours; set => Set(ref _hours, value); }
    public DateTime? BaselineStart { get; set; }
    public DateTime? BaselineEnd { get; set; }
    public bool? CriticalOverride { get; set; }
    /// <summary>Phase bar color (#RRGGBB) -- old app's phase color picker.</summary>
    public string Color { get; set; } = "";

    public bool IsLate => !IsPhase && PercentComplete < 100 && Status != "Done" && EndDate < DateTime.Today;
    public string KindLabel => IsPhase ? "Phase" : IsMilestone ? "Milestone" : "Task";
    public string PhaseLabel => Phase?.Name ?? "";
    public string BaselineLabel => BaselineStart is DateTime b && BaselineEnd is DateTime e
        ? (b.Date == StartDate.Date && e.Date == EndDate.Date ? "On plan" : $"{(EndDate - e).Days:+#;-#;0}d vs plan") : "";

    public override string ToString() => Name;

    public string DependsOnLabel => string.Join(", ", Deps.Select(d => d.Label));
}

/// <summary>One dependency: the task waited on, the link type and the lag in working days.</summary>
public record DepLink(ProjectTaskViewModel Task, string Type, int Lag)
{
    public string Label => (Type switch { "SS" => "Starts with ", "FF" => "Finishes with ", "SF" => "Finishes at start of ", _ => "After " })
                           + Task.Name + (Lag != 0 ? $" {Lag:+#;-#}d" : "");
}
