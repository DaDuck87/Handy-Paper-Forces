using System;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

public class EmployeeEditViewModel : ViewModelBase
{
    private readonly int _id;

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private decimal _hourlyRate;
    public decimal HourlyRate { get => _hourlyRate; set => Set(ref _hourlyRate, value); }

    private decimal _mileageRatePerMile = 0.67m;
    public decimal MileageRatePerMile { get => _mileageRatePerMile; set => Set(ref _mileageRatePerMile, value); }

    private bool _active = true;
    public bool Active { get => _active; set => Set(ref _active, value); }

    private string _email = "";
    public string Email { get => _email; set => Set(ref _email, value); }

    private string _phone = "";
    public string Phone { get => _phone; set => Set(ref _phone, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    private string _position = "";
    public string Position { get => _position; set => Set(ref _position, value); }
    /// <summary>Who this person reports to: any other employee, or none.</summary>
    public System.Collections.Generic.List<Employee?> Supervisors { get; } = new();
    private Employee? _supervisor;
    public Employee? Supervisor { get => _supervisor; set => Set(ref _supervisor, value); }
    private DateTime? _hireDate = DateTime.Today;
    public DateTime? HireDate { get => _hireDate; set => Set(ref _hireDate, value); }
    public string[] PayTypes { get; } = { "Hourly", "Salary" };
    private string _payType = "Hourly";
    public string PayType { get => _payType; set { if (Set(ref _payType, value)) OnPropertyChanged(nameof(IsSalary)); } }
    public bool IsSalary => PayType == "Salary";
    private decimal _salaryPerPeriod;
    public decimal SalaryPerPeriod { get => _salaryPerPeriod; set => Set(ref _salaryPerPeriod, value); }
    private decimal _costRate;
    public decimal CostRate { get => _costRate; set => Set(ref _costRate, value); }
    private string _address = "";
    public string Address { get => _address; set => Set(ref _address, value); }
    private string _emergencyName = "";
    public string EmergencyName { get => _emergencyName; set => Set(ref _emergencyName, value); }
    private string _emergencyPhone = "";
    public string EmergencyPhone { get => _emergencyPhone; set => Set(ref _emergencyPhone, value); }

    public EmployeeEditViewModel(Employee employee)
    {
        _id = employee.Id;
        RememberVersion<Employee>(_id);
        _name = employee.Name;
        _hourlyRate = employee.HourlyRate;
        _mileageRatePerMile = employee.MileageRatePerMile;
        _active = employee.Id == 0 ? true : employee.Active;
        _email = employee.Email;
        _phone = employee.Phone;
        _notes = employee.Notes;
        _position = employee.Position;
        using (var db = new AppDbContext())
        {
            Supervisors.Add(null);
            foreach (var e in System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderBy(
                         System.Linq.Enumerable.Where(db.Employees, e => e.Id != employee.Id && (e.Active || e.Id == employee.SupervisorId)), e => e.Name)))
                Supervisors.Add(e);
            _supervisor = System.Linq.Enumerable.FirstOrDefault(Supervisors, s => s != null && s.Id == employee.SupervisorId);
        }
        _hireDate = employee.Id == 0 ? DateTime.Today : employee.HireDate;
        _payType = string.IsNullOrWhiteSpace(employee.PayType) ? "Hourly" : employee.PayType;
        _salaryPerPeriod = employee.SalaryPerPeriod;
        _costRate = employee.CostRate;
        _address = employee.Address;
        _emergencyName = employee.EmergencyContactName;
        _emergencyPhone = employee.EmergencyContactPhone;
    }

    public bool Save()
    {
        if (!Services.InputCheck.Confirm(Email, Phone)) return false;
        using var db = new AppDbContext();
        Employee entity = _id == 0 ? new Employee() : db.Employees.Find(_id) ?? new Employee();
        if (!VersionOk(db, entity, "employee")) return false;

        entity.Name = Name.Trim();
        entity.HourlyRate = HourlyRate;
        entity.MileageRatePerMile = MileageRatePerMile;
        entity.Active = Active;
        entity.Email = Email.Trim();
        entity.Phone = Phone.Trim();
        entity.Notes = Notes.Trim();
        entity.Position = Position.Trim();
        entity.SupervisorId = Supervisor?.Id;
        entity.HireDate = HireDate;
        entity.PayType = PayType;
        entity.SalaryPerPeriod = SalaryPerPeriod;
        entity.CostRate = CostRate;
        entity.Address = Address.Trim();
        entity.EmergencyContactName = EmergencyName.Trim();
        entity.EmergencyContactPhone = EmergencyPhone.Trim();

        if (_id == 0) db.Employees.Add(entity);
        db.SaveChanges(); VersionSaved(entity);
        VersionSaved(entity);
        return true;
    }
}
