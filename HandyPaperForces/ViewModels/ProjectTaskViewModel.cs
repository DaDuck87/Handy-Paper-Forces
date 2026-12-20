using System.Linq;
using System;

namespace HandyPaperForces.ViewModels;

public class ProjectTaskViewModel : ViewModelBase
{
    public int Id { get; set; }

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private DateTime _startDate = DateTime.Today;
    public DateTime StartDate { get => _startDate; set { if (Set(ref _startDate, value)) DatesChanged(); } }

    private int _durationDays = 1;
    public int DurationDays { get => _durationDays; set { if (Set(ref _durationDays, value)) DatesChanged(); } }

    private decimal _durationHours;
    /// <summary>Shop hours for tasks measured in hours/minutes (0 = whole-day task).</summary>
    public decimal DurationHours { get => _durationHours; set { if (Set(ref _durationHours, value)) DatesChanged(); } }
    public bool IsHourly => DurationHours > 0;
    public string DurationLabel => HandyPaperForces.Models.ShopCalendar.FormatLength(DurationDays, DurationHours);
    public DateTime StartMoment => HandyPaperForces.Models.ProjectTask.Moments(StartDate, DurationDays, DurationHours).start;
    public DateTime EndMoment => HandyPaperForces.Models.ProjectTask.Moments(StartDate, DurationDays, DurationHours).end;
    public string StartLabel => IsHourly ? StartMoment.ToString("MM/dd/yyyy h:mm tt") : StartDate.ToString("MM/dd/yyyy");
    public string EndLabel => IsHourly ? EndMoment.ToString("MM/dd/yyyy h:mm tt") : EndDate.ToString("MM/dd/yyyy");
    private int _sortOrder;
    public int SortOrder { get => _sortOrder; set => Set(ref _sortOrder, value); }

    private void DatesChanged()
    {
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

    public DateTime EndDate => IsHourly ? EndMoment.Date : HandyPaperForces.Models.ShopCalendar.EndDate(StartDate, DurationDays);

    /// <summary>Set when the task came from an assembly added to the project.</summary>
    public ProjectAssemblyItem? FromAssembly { get; set; }
    public string AssemblyLabel => FromAssembly?.ToString() ?? "";

    private bool _isPhase;
    public bool IsPhase { get => _isPhase; set { Set(ref _isPhase, value); OnPropertyChanged(nameof(KindLabel)); } }
    private bool _isMilestone;
    public bool IsMilestone { get => _isMilestone; set { Set(ref _isMilestone, value); OnPropertyChanged(nameof(KindLabel)); } }
    private ProjectTaskViewModel? _phase;
    public ProjectTaskViewModel? Phase { get => _phase; set { Set(ref _phase, value); OnPropertyChanged(nameof(PhaseLabel)); } }
    private int _percent;
    public int PercentComplete { get => _percent; set { Set(ref _percent, Math.Clamp(value, 0, 100)); OnPropertyChanged(nameof(IsLate)); } }
    private string _owner = "";
    public string Owner { get => _owner; set => Set(ref _owner, value); }
    private string _status = "Not started";
    public string Status { get => _status; set { Set(ref _status, value); OnPropertyChanged(nameof(IsLate)); } }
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
