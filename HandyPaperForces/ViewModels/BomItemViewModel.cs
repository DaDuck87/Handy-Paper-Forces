using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

public class BomItemViewModel : ViewModelBase
{
    public int Id { get; set; }

    private Part? _componentPart;
    public Part? ComponentPart
    {
        get => _componentPart;
        set { if (Set(ref _componentPart, value)) OnPropertyChanged(nameof(ComponentLabel)); }
    }

    private HousePart? _componentHousePart;
    public HousePart? ComponentHousePart
    {
        get => _componentHousePart;
        set { if (Set(ref _componentHousePart, value)) OnPropertyChanged(nameof(ComponentLabel)); }
    }

    private decimal _quantity = 1;
    public decimal Quantity { get => _quantity; set => Set(ref _quantity, value); }

    public string ComponentLabel => ComponentPart != null
        ? $"{ComponentPart.PartNumber} - {ComponentPart.Name} (Part)"
        : ComponentHousePart != null
            ? $"{ComponentHousePart.PartNumber} - {ComponentHousePart.Name} (House Part)"
            : "(none)";
}
