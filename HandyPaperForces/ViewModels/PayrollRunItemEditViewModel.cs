namespace HandyPaperForces.ViewModels;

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
        set { if (Set(ref _hourlyRate, value)) OnPropertyChanged(nameof(GrossPay)); }
    }

    private decimal _regularHours;
    public decimal RegularHours
    {
        get => _regularHours;
        set { if (Set(ref _regularHours, value)) OnPropertyChanged(nameof(GrossPay)); }
    }

    private decimal _overtimeHours;
    public decimal OvertimeHours
    {
        get => _overtimeHours;
        set { if (Set(ref _overtimeHours, value)) OnPropertyChanged(nameof(GrossPay)); }
    }

    private decimal _mileageReimbursement;
    public decimal MileageReimbursement
    {
        get => _mileageReimbursement;
        set { if (Set(ref _mileageReimbursement, value)) OnPropertyChanged(nameof(GrossPay)); }
    }

    public decimal GrossPay => RegularHours * HourlyRate + OvertimeHours * HourlyRate * 1.5m + MileageReimbursement;
}
