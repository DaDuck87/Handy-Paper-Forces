using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

/// <summary>
/// One line in an estimate being edited. Snapshots Name/Group/Style/MinutesPerUnit from the
/// library component at the moment it's added, so later edits to the library component don't
/// rewrite the history of this estimate.
/// </summary>
public class TimeEstimateItemEditViewModel : ViewModelBase
{
    public int Id { get; set; }
    public int? ComponentId { get; set; }

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private string _group = "";
    public string Group { get => _group; set => Set(ref _group, value); }

    private string _style = "";
    public string Style { get => _style; set => Set(ref _style, value); }

    private decimal _minutesPerUnit;
    public decimal MinutesPerUnit
    {
        get => _minutesPerUnit;
        set { if (Set(ref _minutesPerUnit, value)) OnPropertyChanged(nameof(TotalMinutes)); }
    }

    private decimal _quantity = 1;
    public decimal Quantity
    {
        get => _quantity;
        set { if (Set(ref _quantity, value)) OnPropertyChanged(nameof(TotalMinutes)); }
    }

    public int SortOrder { get; set; }

    public decimal TotalMinutes => MinutesPerUnit * Quantity;

    public static TimeEstimateItemEditViewModel FromComponent(FabricationComponent c) => new()
    {
        ComponentId = c.Id,
        Name = c.Name,
        Group = c.Group,
        Style = c.Style,
        MinutesPerUnit = c.MinutesPerUnit,
        Quantity = 1
    };
}
