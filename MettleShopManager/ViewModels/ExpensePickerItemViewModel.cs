using System;

namespace MettleShopManager.ViewModels;

public class ExpensePickerItemViewModel : ViewModelBase
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }

    private bool _isChecked;
    public bool IsChecked { get => _isChecked; set => Set(ref _isChecked, value); }
}
