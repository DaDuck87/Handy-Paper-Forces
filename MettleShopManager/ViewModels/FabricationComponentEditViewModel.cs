using Microsoft.EntityFrameworkCore;
using System.Collections.ObjectModel;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

public class FabricationComponentEditViewModel : ViewModelBase
{
    private readonly int _id;

    public string[] StyleOptions { get; } =
        { "Cut", "Bend", "Weld", "Drill", "Grind", "Assemble", "Finish", "Paint", "Other" };

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private string _group = "";
    public string Group { get => _group; set => Set(ref _group, value); }

    private string _style = "Cut";
    public string Style { get => _style; set => Set(ref _style, value); }

    private decimal _minutesPerUnit = 1;
    /// <summary>Total minutes per piece: typed in when there are no steps, otherwise the steps' total.</summary>
    public decimal MinutesPerUnit
    {
        get => Steps.Count > 0 ? ComponentOperation.Total(Steps.Select(r => r.ToOperation())) : _minutesPerUnit;
        set { if (Steps.Count == 0) Set(ref _minutesPerUnit, value); }
    }
    public bool TotalIsTyped => Steps.Count == 0;
    public bool TotalIsComputed => Steps.Count > 0;

    /// <summary>The steps each piece goes through, each with its own time.</summary>
    public ObservableCollection<StepRow> Steps { get; } = new();
    public string[] StepOptions { get; } =
        { "Cut", "Weld", "Drill detail", "Deburr", "Install inserts", "Bend", "Drill", "Grind", "Assemble", "Finish", "Paint", "Other" };
    public RelayCommand AddStepCommand { get; }
    public RelayCommand RemoveStepCommand { get; }
    public RelayCommand MoveStepUpCommand { get; }
    public RelayCommand MoveStepDownCommand { get; }
    private StepRow? _selectedStep;
    public StepRow? SelectedStep { get => _selectedStep; set => Set(ref _selectedStep, value); }

    public class StepRow : ViewModelBase
    {
        private string _step = "Cut";
        public string Step { get => _step; set => Set(ref _step, value ?? ""); }
        private decimal _minutes;
        public decimal MinutesPerPiece { get => _minutes; set => Set(ref _minutes, value); }
        private decimal _share = 100;
        public decimal SharePercent { get => _share; set => Set(ref _share, value); }
        public ComponentOperation ToOperation() => new() { Step = Step.Trim(), MinutesPerPiece = MinutesPerPiece, SharePercent = SharePercent };
    }

    private void StepsChanged()
    {
        OnPropertyChanged(nameof(MinutesPerUnit));
        OnPropertyChanged(nameof(TotalIsTyped));
        OnPropertyChanged(nameof(TotalIsComputed));
    }

    /// <summary>A problem to fix before saving, or null.</summary>
    public string? Problem()
    {
        foreach (var r in Steps)
        {
            if (string.IsNullOrWhiteSpace(r.Step)) return "Every step needs a name (e.g. Cut, Weld, Deburr).";
            if (r.MinutesPerPiece < 0) return $"\"{r.Step}\": minutes can't be negative.";
            if (r.SharePercent <= 0 || r.SharePercent > 100) return $"\"{r.Step}\": % of pieces must be from 1 to 100.";
        }
        if (MinutesPerUnit < 0) return "Minutes per piece can't be negative.";
        return null;
    }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    // System estimator rules
    public string[] ScalesByOptions => SystemEstimator.ScalesByOptions;
    private string _scalesBy = "Manual only";
    public string ScalesBy { get => _scalesBy; set => Set(ref _scalesBy, value); }
    private decimal _qtyPer = 1;
    public decimal QtyPer { get => _qtyPer; set => Set(ref _qtyPer, value); }
    private bool _structuresOnly;
    public bool StructuresOnly { get => _structuresOnly; set => Set(ref _structuresOnly, value); }
    private bool _oversizeOnly;
    public bool OversizeOnly { get => _oversizeOnly; set => Set(ref _oversizeOnly, value); }
    public ObservableCollection<SystemType?> Systems { get; } = new();
    private SystemType? _system;
    public SystemType? System { get => _system; set => Set(ref _system, value); }

    public FabricationComponentEditViewModel(FabricationComponent component)
    {
        _id = component.Id;
        _name = component.Name;
        _group = component.Group;
        _style = string.IsNullOrWhiteSpace(component.Style) ? "Cut" : component.Style;
        _minutesPerUnit = component.MinutesPerUnit;
        foreach (var o in component.Operations.OrderBy(o => o.SortOrder).ThenBy(o => o.Id))
            AddStepRow(new StepRow { Step = o.Step, MinutesPerPiece = o.MinutesPerPiece, SharePercent = o.SharePercent });
        Steps.CollectionChanged += (_, _) => StepsChanged();
        AddStepCommand = new RelayCommand(() =>
        {
            // The first step starts with the whole current time, so the total doesn't jump.
            var row = new StepRow { Step = Steps.Count == 0 ? (string.IsNullOrWhiteSpace(Style) ? "Cut" : Style) : "Weld",
                                    MinutesPerPiece = Steps.Count == 0 ? _minutesPerUnit : 0 };
            AddStepRow(row);
            SelectedStep = row;
        });
        RemoveStepCommand = new RelayCommand(() =>
        {
            if (SelectedStep == null) return;
            if (Steps.Count == 1) _minutesPerUnit = MinutesPerUnit;   // keep the total when the last step goes
            Steps.Remove(SelectedStep);
        }, () => SelectedStep != null);
        // Step order is the order the part's tasks run in on a project.
        MoveStepUpCommand = new RelayCommand(() => MoveStep(-1), () => SelectedStep != null && Steps.IndexOf(SelectedStep) > 0);
        MoveStepDownCommand = new RelayCommand(() => MoveStep(1), () => SelectedStep != null && Steps.IndexOf(SelectedStep) < Steps.Count - 1);
        _notes = component.Notes;
        _scalesBy = string.IsNullOrWhiteSpace(component.ScalesBy) ? "Manual only" : component.ScalesBy;
        _qtyPer = component.QtyPer;
        _structuresOnly = component.StructuresOnly;
        _oversizeOnly = component.OversizeOnly;
        using var db = new AppDbContext();
        Systems.Add(null);
        foreach (var st in db.SystemTypes.OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToList()) Systems.Add(st);
        _system = Systems.FirstOrDefault(x => x?.Id == component.SystemTypeId);
    }

    private void AddStepRow(StepRow row)
    {
        row.PropertyChanged += (_, _) => StepsChanged();
        Steps.Add(row);
    }

    public void Save()
    {
        using var db = new AppDbContext();
        FabricationComponent entity = _id == 0 ? new FabricationComponent()
            : db.FabricationComponents.Include(c => c.Operations).FirstOrDefault(c => c.Id == _id) ?? new FabricationComponent();

        entity.Name = Name.Trim();
        entity.Group = Group.Trim();
        entity.Style = Style;
        entity.MinutesPerUnit = MinutesPerUnit;
        db.ComponentOperations.RemoveRange(entity.Operations);
        entity.Operations = Steps.Select((r, i) => { var o = r.ToOperation(); o.SortOrder = i; return o; }).ToList();
        entity.Notes = Notes.Trim();
        entity.ScalesBy = ScalesBy;
        entity.QtyPer = QtyPer;
        entity.StructuresOnly = StructuresOnly;
        entity.OversizeOnly = OversizeOnly;
        entity.SystemTypeId = System?.Id;

        if (_id == 0) db.FabricationComponents.Add(entity);
        db.SaveChanges();
    }

    private void MoveStep(int by)
    {
        if (SelectedStep is not StepRow row) return;
        int i = Steps.IndexOf(row), j = i + by;
        if (i < 0 || j < 0 || j >= Steps.Count) return;
        Steps.Move(i, j);
        SelectedStep = row;
    }
}
