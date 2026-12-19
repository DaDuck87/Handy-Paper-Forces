using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

public class PurchaseOrderItemEditViewModel : ViewModelBase
{
    public int Id { get; set; }

    private Part? _part;
    public Part? Part { get => _part; set => Set(ref _part, value); }

    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }

    private decimal _qty = 1;
    public decimal Qty
    {
        get => _qty;
        set { if (Set(ref _qty, value)) OnPropertyChanged(nameof(Amount)); }
    }

    private decimal _unitCost;
    public decimal UnitCost
    {
        get => _unitCost;
        set { if (Set(ref _unitCost, value)) OnPropertyChanged(nameof(Amount)); }
    }

    public decimal Amount => Qty * UnitCost;
}
