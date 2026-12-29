namespace MettleShopManager.ViewModels;

public class DocItemEditViewModel : ViewModelBase
{
    public int Id { get; set; }
    // Kept as they are: what part of the project's contract the line bills (see ProjectBilling).
    public int? BillingLineId { get; set; }
    public int? ChangeOrderId { get; set; }
    public bool IsRetainage { get; set; }

    private string _category = "";
    public string Category { get => _category; set => Set(ref _category, value); }

    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }

    private decimal _qty = 1;
    public decimal Qty
    {
        get => _qty;
        set { if (Set(ref _qty, value)) OnPropertyChanged(nameof(Amount)); }
    }

    private decimal _rate;
    public decimal Rate
    {
        get => _rate;
        set { if (Set(ref _rate, value)) OnPropertyChanged(nameof(Amount)); }
    }

    public decimal Amount => Qty * Rate;
}
