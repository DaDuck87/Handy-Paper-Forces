using HandyPaperForces.Data;
using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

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

    public EmployeeEditViewModel(Employee employee)
    {
        _id = employee.Id;
        _name = employee.Name;
        _hourlyRate = employee.HourlyRate;
        _mileageRatePerMile = employee.MileageRatePerMile;
        _active = employee.Id == 0 ? true : employee.Active;
        _email = employee.Email;
        _phone = employee.Phone;
        _notes = employee.Notes;
    }

    public void Save()
    {
        using var db = new AppDbContext();
        Employee entity = _id == 0 ? new Employee() : db.Employees.Find(_id) ?? new Employee();

        entity.Name = Name.Trim();
        entity.HourlyRate = HourlyRate;
        entity.MileageRatePerMile = MileageRatePerMile;
        entity.Active = Active;
        entity.Email = Email.Trim();
        entity.Phone = Phone.Trim();
        entity.Notes = Notes.Trim();

        if (_id == 0) db.Employees.Add(entity);
        db.SaveChanges();
    }
}
