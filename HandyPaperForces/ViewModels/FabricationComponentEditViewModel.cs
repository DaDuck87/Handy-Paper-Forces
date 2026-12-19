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

    public FabricationComponentEditViewModel(FabricationComponent component)
    {
        _id = component.Id;
        _name = component.Name;
        _group = component.Group;
        _style = string.IsNullOrWhiteSpace(component.Style) ? "Cut" : component.Style;
        _minutesPerUnit = component.MinutesPerUnit;
        _notes = component.Notes;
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

        if (_id == 0) db.FabricationComponents.Add(entity);
        db.SaveChanges();
    }
}
