using System;
using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

public class TimeClockEntryEditViewModel : ViewModelBase
{
    private readonly int _id;

    public ObservableCollection<Employee> Employees { get; } = new();

    private Employee? _selectedEmployee;
    public Employee? SelectedEmployee { get => _selectedEmployee; set => Set(ref _selectedEmployee, value); }

    private DateTime _clockIn = DateTime.Now;
    public DateTime ClockIn { get => _clockIn; set => Set(ref _clockIn, value); }

    private DateTime? _clockOut;
    public DateTime? ClockOut { get => _clockOut; set => Set(ref _clockOut, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public TimeClockEntryEditViewModel(int id)
    {
        _id = id;

        using var db = new AppDbContext();
        foreach (var e in db.Employees.OrderBy(e => e.Name))
            Employees.Add(e);

        var entry = db.TimeClockEntries.Find(id);
        if (entry != null)
        {
            SelectedEmployee = Employees.FirstOrDefault(e => e.Id == entry.EmployeeId);
            ClockIn = entry.ClockIn;
            ClockOut = entry.ClockOut;
            Notes = entry.Notes;
        }
    }

    public void Save()
    {
        if (SelectedEmployee == null) return;

        using var db = new AppDbContext();
        var entity = db.TimeClockEntries.Find(_id);
        if (entity == null) return;

        entity.EmployeeId = SelectedEmployee.Id;
        entity.ClockIn = ClockIn;
        entity.ClockOut = ClockOut;
        entity.Notes = Notes.Trim();
        db.SaveChanges();
    }
}
