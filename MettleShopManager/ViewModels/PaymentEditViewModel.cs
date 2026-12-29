using System;

namespace MettleShopManager.ViewModels;

public class PaymentEditViewModel : ViewModelBase
{
    public int Id { get; set; }

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    private string _method = "Cash";
    public string Method { get => _method; set => Set(ref _method, value); }

    private string _reference = "";
    public string Reference { get => _reference; set => Set(ref _reference, value); }

    private decimal _amount;
    public decimal Amount { get => _amount; set => Set(ref _amount, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public static readonly string[] MethodOptions = { "Cash", "Check", "Credit / Debit Card", "Zelle", "Venmo", "PayPal", "Bank Transfer / ACH", "Other", "Card", "Bank Transfer", "Client credit" };
}
