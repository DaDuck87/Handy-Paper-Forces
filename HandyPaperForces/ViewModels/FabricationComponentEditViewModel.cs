using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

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
    public decimal MinutesPerUnit { get => _minutesPerUnit; set => Set(ref _minutesPerUnit, value); }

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

    public void Save()
    {
        using var db = new AppDbContext();
        FabricationComponent entity = _id == 0 ? new FabricationComponent() : db.FabricationComponents.Find(_id) ?? new FabricationComponent();

        entity.Name = Name.Trim();
        entity.Group = Group.Trim();
        entity.Style = Style;
        entity.MinutesPerUnit = MinutesPerUnit;
        entity.Notes = Notes.Trim();
        entity.ScalesBy = ScalesBy;
        entity.QtyPer = QtyPer;
        entity.StructuresOnly = StructuresOnly;
        entity.OversizeOnly = OversizeOnly;
        entity.SystemTypeId = System?.Id;

        if (_id == 0) db.FabricationComponents.Add(entity);
        db.SaveChanges();
    }
}
