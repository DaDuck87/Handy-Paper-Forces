using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

public class PurchaseOrderItemEditViewModel : ViewModelBase
{
    public int Id { get; set; }
    public event System.Action? Changed;

    private Part? _part;
    public Part? Part
    {
        get => _part;
        set
        {
            if (!Set(ref _part, value) || value == null) return;
            if (string.IsNullOrWhiteSpace(Description)) Description = value.ToString();
            if (UnitCost == 0) UnitCost = value.UnitCost;
            Category = "Materials";
        }
    }

    private string _category = "Materials";
    public string Category { get => _category; set => Set(ref _category, value); }

    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }

    private decimal _qty = 1;
    public decimal Qty
    {
        get => _qty;
        set { if (Set(ref _qty, value)) { OnPropertyChanged(nameof(Amount)); OnPropertyChanged(nameof(Remaining)); Changed?.Invoke(); } }
    }

    private decimal _unitCost;
    public decimal UnitCost
    {
        get => _unitCost;
        set { if (Set(ref _unitCost, value)) { OnPropertyChanged(nameof(Amount)); Changed?.Invoke(); } }
    }

    private decimal _qtyReceived;
    public decimal QtyReceived { get => _qtyReceived; set { Set(ref _qtyReceived, value); OnPropertyChanged(nameof(Remaining)); } }
    public decimal Remaining => System.Math.Max(0, Qty - QtyReceived);

    private decimal _receiveNow;
    public decimal ReceiveNow { get => _receiveNow; set => Set(ref _receiveNow, value); }

    public decimal Amount => Qty * UnitCost;
}
