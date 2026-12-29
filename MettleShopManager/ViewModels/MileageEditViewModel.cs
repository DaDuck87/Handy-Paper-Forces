using System;
using System.Collections.ObjectModel;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

public class MileageEditViewModel : ViewModelBase
{
    private readonly int _id;

    public ObservableCollection<Employee> Employees { get; } = new();

    private Employee? _selectedEmployee;
    public Employee? SelectedEmployee
    {
        get => _selectedEmployee;
        set
        {
            if (Set(ref _selectedEmployee, value) && value != null)
                RatePerMile = value.MileageRatePerMile > 0 ? value.MileageRatePerMile : _companyRate;
        }
    }

    private decimal _companyRate = 0.67m; // Settings > General > Mileage rate

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    private decimal _miles;
    public decimal Miles
    {
        get => _miles;
        set { if (Set(ref _miles, value)) OnPropertyChanged(nameof(Reimbursement)); }
    }

    private decimal _ratePerMile = 0.67m;
    public decimal RatePerMile
    {
        get => _ratePerMile;
        set { if (Set(ref _ratePerMile, value)) OnPropertyChanged(nameof(Reimbursement)); }
    }

    public decimal Reimbursement => Miles * RatePerMile;

    private string _purpose = "";
    public string Purpose { get => _purpose; set => Set(ref _purpose, value); }
    private string _from = "";
    public string From { get => _from; set => Set(ref _from, value); }
    private string _to = "";
    public string To { get => _to; set => Set(ref _to, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public MileageEditViewModel(MileageEntry entry)
    {
        _id = entry.Id;

        using var db = new AppDbContext();
        foreach (var e in db.Employees.OrderBy(e => e.Name))
            Employees.Add(e);

        Date = entry.Id == 0 ? DateTime.Today : entry.Date;
        if (entry.EmployeeId is int eid) _selectedEmployee = Employees.FirstOrDefault(e => e.Id == eid);
        Miles = entry.Miles;
        var co = db.Companies.FirstOrDefault();
        if (co != null && co.MileageRate > 0) _companyRate = co.MileageRate;
        RatePerMile = entry.Id == 0 ? _companyRate : entry.RatePerMile;
        Purpose = entry.Purpose;
        From = entry.From;
        To = entry.To;
        Notes = entry.Notes;
    }

    public void Save()
    {
        using var db = new AppDbContext();
        MileageEntry entity = _id == 0 ? new MileageEntry() : db.MileageEntries.Find(_id) ?? new MileageEntry();

        entity.Date = Date;
        entity.EmployeeId = SelectedEmployee?.Id;
        entity.Miles = Miles;
        entity.RatePerMile = RatePerMile;
        entity.Purpose = Purpose.Trim();
        entity.From = From.Trim();
        entity.To = To.Trim();
        entity.Notes = Notes.Trim();

        if (_id == 0) db.MileageEntries.Add(entity);
        db.SaveChanges();
    }
}
