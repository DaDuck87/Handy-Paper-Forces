using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

/// <summary>One component line in the system calculator (the Include box is editable).</summary>
public class CalcLineRow : ViewModelBase
{
    public FabricationComponent Component { get; init; } = null!;
    public string Group => string.IsNullOrWhiteSpace(Component.Group) ? "Other" : Component.Group;
    public string Name => Component.Name;
    public string Note => Component.Notes;
    public decimal MinEach => Component.MinutesPerUnit;
    public decimal QtyPer => Component.QtyPer;
    public string ScalesBy => Component.ScalesBy;
    public string SystemName => Component.SystemType?.Name ?? "All systems";

    private bool _included = true;
    public bool Included { get => _included; set { if (Set(ref _included, value)) Changed?.Invoke(); } }

    private bool _counts = true;
    public bool Counts { get => _counts; set { Set(ref _counts, value); OnPropertyChanged(nameof(Status)); } }
    private string _reason = "";
    public string Reason { get => _reason; set { Set(ref _reason, value); OnPropertyChanged(nameof(Status)); } }
    public string Status => Counts ? "" : Reason;

    private decimal _qty;
    public decimal Qty { get => _qty; set => Set(ref _qty, value); }
    private decimal _minutes;
    public decimal Minutes { get => _minutes; set { Set(ref _minutes, value); OnPropertyChanged(nameof(Hours)); } }
    public decimal Hours => Minutes / 60m;

    public Action? Changed { get; set; }
}

/// <summary>
/// The original app's Manufacturing Time Estimator: pick a system (Signature, Perfect Fit...), set
/// panel size, single/double/triple counts and structures, and the component quantities and hours
/// work themselves out. Each system remembers its inputs ("Save as default").
/// </summary>
public class SystemCalculatorViewModel : ViewModelBase
{
    private bool _loading;
    public event Action? Recalculated;

    public ObservableCollection<SystemType?> Systems { get; } = new();
    private SystemType? _selectedSystem;
    public SystemType? SelectedSystem
    {
        get => _selectedSystem;
        set
        {
            if (!Set(ref _selectedSystem, value)) return;
            if (!_loading && value != null) ApplyDefaults(value);
            if (!_loading) RefreshVisible();
            OnPropertyChanged(nameof(SaveDefaultText));
            OnPropertyChanged(nameof(HasSystem));
            Recalc();
        }
    }
    public bool HasSystem => SelectedSystem != null;
    public string SaveDefaultText => SelectedSystem == null ? "" : $"Save as \"{SelectedSystem.Name}\" default";

    private bool _enabled;
    public bool Enabled { get => _enabled; set { if (Set(ref _enabled, value)) Recalc(); } }

    private decimal _width = 96, _height = 168, _multS = 1, _multD = 2, _multT = 3, _qtyS = 1, _qtyD, _qtyT, _structures, _shopHours = 8, _workers = 1;
    public decimal Width { get => _width; set { if (Set(ref _width, value)) Recalc(); } }
    public decimal Height { get => _height; set { if (Set(ref _height, value)) Recalc(); } }
    public decimal MultSingle { get => _multS; set { if (Set(ref _multS, value)) Recalc(); } }
    public decimal MultDouble { get => _multD; set { if (Set(ref _multD, value)) Recalc(); } }
    public decimal MultTriple { get => _multT; set { if (Set(ref _multT, value)) Recalc(); } }
    public decimal QtySingle { get => _qtyS; set { if (Set(ref _qtyS, value)) Recalc(); } }
    public decimal QtyDouble { get => _qtyD; set { if (Set(ref _qtyD, value)) Recalc(); } }
    public decimal QtyTriple { get => _qtyT; set { if (Set(ref _qtyT, value)) Recalc(); } }
    public decimal Structures { get => _structures; set { if (Set(ref _structures, value)) Recalc(); } }
    public decimal ShopHours { get => _shopHours; set { if (Set(ref _shopHours, value)) Recalc(); } }
    public decimal Workers { get => _workers; set { if (Set(ref _workers, value)) Recalc(); } }

    // Rows for the chosen system (components tied to another system are hidden, like the old app).
    public ObservableCollection<CalcLineRow> Lines { get; } = new();
    private readonly List<CalcLineRow> _allRows = new();
    private List<FabricationComponent> _library = new();

    private void RefreshVisible()
    {
        Lines.Clear();
        foreach (var r in _allRows)
            if (r.Component.SystemTypeId == null || SelectedSystem == null || r.Component.SystemTypeId == SelectedSystem.Id)
                Lines.Add(r);
    }

    // Results
    private EstimatorResult _result = new();
    public decimal Units => _result.Units;
    public decimal Panels => _result.Panels;
    public decimal TotalHours => Enabled ? _result.TotalHours : 0;
    public decimal ShopDays => _result.ShopDays;
    public decimal CrewDays => _result.CrewDays;
    public string SizeText
    {
        get
        {
            var longSide = Math.Max(Width, Height);
            return $"{Width / 12m:0.0}' x {Height / 12m:0.0}'. Long side {longSide:0.#}\"" +
                   (longSide > SystemEstimator.OversizeInches ? " - over 144\", so oversize-only components count." : ".");
        }
    }
    public string SummaryText => $"Units (single + double + triple): {Units:0.##}   ·   Panels (x multipliers): {Panels:0.##}";
    public string TotalText => $"System total: {_result.TotalHours:0.00} hours  (~{ShopDays:0.00} shop days, ~{CrewDays:0.00} days with {Workers:0.#} worker(s))";

    // Push the hours onto a project's schedule
    public ObservableCollection<Project> Projects { get; } = new();
    private Project? _selectedProject;
    public Project? SelectedProject { get => _selectedProject; set => Set(ref _selectedProject, value); }

    public RelayCommand SaveDefaultCommand { get; }
    public RelayCommand IncludeAllCommand { get; }

    public SystemCalculatorViewModel()
    {
        SaveDefaultCommand = new RelayCommand(SaveDefault, () => SelectedSystem != null);
        IncludeAllCommand = new RelayCommand(() => { _loading = true; foreach (var l in _allRows) l.Included = true; _loading = false; Recalc(); });
    }

    public void Load(AppDbContext db, TimeEstimate? e)
    {
        _loading = true;
        Systems.Clear();
        Systems.Add(null); // "All / not system-specific"
        foreach (var s in db.SystemTypes.OrderBy(s => s.SortOrder).ThenBy(s => s.Name).ToList()) Systems.Add(s);
        _library = db.FabricationComponents.Include(c => c.SystemType).ToList()
            .Where(SystemEstimator.UsesCalculator)
            .OrderBy(c => GroupOrder(c.Group)).ThenBy(c => c.Id).ToList();
        foreach (var p in db.Projects.OrderBy(p => p.Name).ToList()) Projects.Add(p);

        HashSet<int> excluded = new();
        if (e != null)
        {
            _enabled = e.UseSystemCalculator;
            _selectedSystem = Systems.FirstOrDefault(s => s?.Id == e.SystemTypeId);
            _width = e.Width; _height = e.Height;
            _multS = e.MultSingle; _multD = e.MultDouble; _multT = e.MultTriple;
            _qtyS = e.QtySingle; _qtyD = e.QtyDouble; _qtyT = e.QtyTriple;
            _structures = e.Structures; _shopHours = e.ShopHours; _workers = e.Workers;
            excluded = EstimatorInputs.ParseIds(e.ExcludedComponentIds);
            _selectedProject = Projects.FirstOrDefault(p => p.Id == e.ProjectId);
        }
        else
        {
            _enabled = true; // new estimates start with the calculator on
            _shopHours = ShopCalendar.HoursPerDay;
        }

        _allRows.Clear();
        foreach (var c in _library)
            _allRows.Add(new CalcLineRow { Component = c, Included = !excluded.Contains(c.Id), Changed = Recalc });
        _loading = false;
        RefreshVisible();
        RaiseAll();
        Recalc();
    }

    private static int GroupOrder(string g) => g switch
    {
        "Panels" => 0, "Welding" => 1, "Steel" => 2, "Structures" => 3, "Assembly" => 4, _ => 5,
    };

    private void ApplyDefaults(SystemType s)
    {
        _loading = true;
        _width = s.Width; _height = s.Height;
        _multS = s.MultSingle; _multD = s.MultDouble; _multT = s.MultTriple;
        _qtyS = s.QtySingle; _qtyD = s.QtyDouble; _qtyT = s.QtyTriple;
        _structures = s.Structures; _shopHours = s.ShopHours; _workers = s.Workers;
        var ex = EstimatorInputs.ParseIds(s.ExcludedComponentIds);
        foreach (var l in _allRows) l.Included = !ex.Contains(l.Component.Id);
        _loading = false;
        RaiseAll();
    }

    private void RaiseAll()
    {
        foreach (var n in new[] { nameof(Enabled), nameof(SelectedSystem), nameof(Width), nameof(Height), nameof(MultSingle), nameof(MultDouble),
                     nameof(MultTriple), nameof(QtySingle), nameof(QtyDouble), nameof(QtyTriple), nameof(Structures), nameof(ShopHours),
                     nameof(Workers), nameof(SelectedProject), nameof(HasSystem), nameof(SaveDefaultText) })
            OnPropertyChanged(n);
    }

    public EstimatorInputs Inputs() => new()
    {
        SystemTypeId = SelectedSystem?.Id, Width = Width, Height = Height,
        MultSingle = MultSingle, MultDouble = MultDouble, MultTriple = MultTriple,
        QtySingle = QtySingle, QtyDouble = QtyDouble, QtyTriple = QtyTriple,
        Structures = Structures, ShopHours = ShopHours, Workers = Workers,
        Excluded = _allRows.Where(l => !l.Included).Select(l => l.Component.Id).ToHashSet(),
    };

    public string ExcludedIds => EstimatorInputs.FormatIds(_allRows.Where(l => !l.Included).Select(l => l.Component.Id));

    public void Recalc()
    {
        if (_loading) return;
        _result = SystemEstimator.Calculate(_library, Inputs());
        var byId = _result.Lines.ToDictionary(l => l.Component.Id);
        foreach (var row in _allRows)
        {
            if (byId.TryGetValue(row.Component.Id, out var r))
            {
                row.Counts = r.Counts; row.Reason = r.Reason; row.Qty = r.Qty; row.Minutes = r.Minutes;
            }
            else
            {
                row.Counts = false; row.Reason = $"Only for {row.SystemName}"; row.Qty = 0; row.Minutes = 0;
            }
        }
        foreach (var n in new[] { nameof(Units), nameof(Panels), nameof(TotalHours), nameof(ShopDays), nameof(CrewDays),
                     nameof(SizeText), nameof(SummaryText), nameof(TotalText) })
            OnPropertyChanged(n);
        Recalculated?.Invoke();
    }

    /// <summary>Hours per component group (Panels, Welding, Steel, ...), only lines that count.</summary>
    public List<(string Group, decimal Hours)> GroupHours() =>
        Lines.Where(l => l.Hours > 0).GroupBy(l => l.Group)
            .Select(g => (g.Key, g.Sum(l => l.Hours))).ToList();

    private void SaveDefault()
    {
        if (SelectedSystem == null) return;
        if (MessageBox.Show(
                $"Save the current panel size, unit counts, structures, hours and include boxes as the default for \"{SelectedSystem.Name}\"?\n\n" +
                $"Picking \"{SelectedSystem.Name}\" on any estimate will fill these in automatically.",
                "Save system default", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var s = db.SystemTypes.Find(SelectedSystem.Id);
        if (s == null) return;
        s.Width = Width; s.Height = Height;
        s.MultSingle = MultSingle; s.MultDouble = MultDouble; s.MultTriple = MultTriple;
        s.QtySingle = QtySingle; s.QtyDouble = QtyDouble; s.QtyTriple = QtyTriple;
        s.Structures = Structures; s.ShopHours = ShopHours; s.Workers = Workers;
        s.ExcludedComponentIds = ExcludedIds;
        db.SaveChanges();

        // Keep the in-memory copy in step so re-picking the system uses the new defaults.
        SelectedSystem.Width = s.Width; SelectedSystem.Height = s.Height;
        SelectedSystem.MultSingle = s.MultSingle; SelectedSystem.MultDouble = s.MultDouble; SelectedSystem.MultTriple = s.MultTriple;
        SelectedSystem.QtySingle = s.QtySingle; SelectedSystem.QtyDouble = s.QtyDouble; SelectedSystem.QtyTriple = s.QtyTriple;
        SelectedSystem.Structures = s.Structures; SelectedSystem.ShopHours = s.ShopHours; SelectedSystem.Workers = s.Workers;
        SelectedSystem.ExcludedComponentIds = s.ExcludedComponentIds;
        MessageBox.Show($"Saved as the default for \"{s.Name}\".", "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public void SaveInto(TimeEstimate e)
    {
        e.UseSystemCalculator = Enabled;
        e.SystemTypeId = SelectedSystem?.Id;
        e.Width = Width; e.Height = Height;
        e.MultSingle = MultSingle; e.MultDouble = MultDouble; e.MultTriple = MultTriple;
        e.QtySingle = QtySingle; e.QtyDouble = QtyDouble; e.QtyTriple = QtyTriple;
        e.Structures = Structures; e.ShopHours = ShopHours; e.Workers = Workers;
        e.ExcludedComponentIds = ExcludedIds;
        e.CalculatedHours = Math.Round(_result.TotalHours, 4);
        e.ProjectId = SelectedProject?.Id;
    }

    /// <summary>Adds one schedule task per component group to the chosen project, in order,
    /// after the project's existing tasks. Returns a message for the user.</summary>
    public string AddToProject(string estimateName, decimal manualHours)
    {
        if (SelectedProject == null) return "Choose a project first.";
        var groups = Enabled ? GroupHours() : new List<(string, decimal)>();
        if (manualHours > 0) groups.Add(("Other components", manualHours));
        if (groups.Count == 0) return "There are no hours to add yet.";

        var hoursPerDay = (ShopHours > 0 ? ShopHours : 8m) * (Workers > 0 ? Workers : 1m);
        using var db = new AppDbContext();
        var project = db.Projects.Include(p => p.Tasks).First(p => p.Id == SelectedProject.Id);
        var last = project.Tasks.Where(t => !t.IsPhase).OrderByDescending(t => t.EndDate).FirstOrDefault();   // nothing may wait on a phase
        var start = last == null ? ShopCalendar.NextWorkDay(project.StartDate) : ShopCalendar.NextWorkDay(last.EndDate.AddDays(1));

        ProjectTask? prev = last;
        var label = string.IsNullOrWhiteSpace(estimateName) ? "Estimate" : estimateName.Trim();
        var added = new List<ProjectTask>();
        foreach (var (group, hours) in groups)
        {
            var t = new ProjectTask
            {
                Name = $"{label}: {group} ({hours:0.#} h)",
                StartDate = start,
                DurationDays = Math.Max(1, (int)Math.Ceiling(hours / hoursPerDay)),
            };
            project.Tasks.Add(t);
            db.SaveChanges();
            if (prev != null) { t.DependsOnTaskId = prev.Id; db.SaveChanges(); }
            prev = t;
            start = ShopCalendar.NextWorkDay(t.EndDate.AddDays(1));
            added.Add(t);
        }
        try { ShopScheduler.RunAll(); } catch (Exception ex) { App.LogError(ex); ScheduleCascadeService.Recalculate(project.Id); }
        return $"Added {added.Count} task(s) to {project.Name}'s schedule ({groups.Sum(g => g.Item2):0.##} hours).";
    }
}
