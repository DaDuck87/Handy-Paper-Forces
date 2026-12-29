namespace MettleShopManager.ViewModels;

public class PayrollRunItemEditViewModel : ViewModelBase
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }

    private string _employeeName = "";
    public string EmployeeName { get => _employeeName; set => Set(ref _employeeName, value); }

    private decimal _hourlyRate;
    public decimal HourlyRate
    {
        get => _hourlyRate;
        set { if (Set(ref _hourlyRate, value)) OnPropertyChanged(nameof(GrossPay)); OnPropertyChanged(nameof(Withheld)); OnPropertyChanged(nameof(NetPay)); }
    }

    private decimal _regularHours;
    public decimal RegularHours
    {
        get => _regularHours;
        set { if (Set(ref _regularHours, value)) OnPropertyChanged(nameof(GrossPay)); OnPropertyChanged(nameof(Withheld)); OnPropertyChanged(nameof(NetPay)); }
    }

    private decimal _overtimeHours;
    public decimal OvertimeHours
    {
        get => _overtimeHours;
        set { if (Set(ref _overtimeHours, value)) OnPropertyChanged(nameof(GrossPay)); OnPropertyChanged(nameof(Withheld)); OnPropertyChanged(nameof(NetPay)); }
    }

    private decimal _mileageReimbursement;
    public decimal MileageReimbursement
    {
        get => _mileageReimbursement;
        set { if (Set(ref _mileageReimbursement, value)) OnPropertyChanged(nameof(GrossPay)); OnPropertyChanged(nameof(Withheld)); OnPropertyChanged(nameof(NetPay)); }
    }

    private decimal _flatPay;
    /// <summary>Salary for the period (salaried employees).</summary>
    public decimal FlatPay
    {
        get => _flatPay;
        set { if (Set(ref _flatPay, value)) { OnPropertyChanged(nameof(GrossPay)); OnPropertyChanged(nameof(Withheld)); OnPropertyChanged(nameof(NetPay)); } }
    }

    private decimal _withholdingPct;
    /// <summary>Withholding / deductions % -- whatever you enter; it is not calculated here.</summary>
    public decimal WithholdingPct
    {
        get => _withholdingPct;
        set { if (Set(ref _withholdingPct, value)) { OnPropertyChanged(nameof(Withheld)); OnPropertyChanged(nameof(NetPay)); } }
    }

    public decimal GrossPay => RegularHours * HourlyRate + OvertimeHours * HourlyRate * 1.5m + FlatPay + MileageReimbursement;
    public decimal Withheld => System.Math.Round(GrossPay * WithholdingPct / 100m, 2, System.MidpointRounding.AwayFromZero);
    public decimal NetPay => GrossPay - Withheld;
}
