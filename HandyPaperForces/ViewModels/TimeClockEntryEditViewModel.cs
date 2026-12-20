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

    public ObservableCollection<JobOption> Jobs { get; } = new();
    private JobOption? _selectedJob;
    public JobOption? SelectedJob { get => _selectedJob; set => Set(ref _selectedJob, value); }
    private string _manualHours = "";
    /// <summary>Hours typed in by hand; when set, it is used instead of clock in/out.</summary>
    public string ManualHours { get => _manualHours; set => Set(ref _manualHours, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public TimeClockEntryEditViewModel(int id)
    {
        _id = id;

        using var db = new AppDbContext();
        foreach (var e in db.Employees.OrderBy(e => e.Name))
            Employees.Add(e);

        foreach (var j in JobOption.Load(db, openOnly: false)) Jobs.Add(j);
        var entry = db.TimeClockEntries.Find(id);
        if (entry != null)
        {
            SelectedEmployee = Employees.FirstOrDefault(e => e.Id == entry.EmployeeId);
            ClockIn = entry.ClockIn;
            ClockOut = entry.ClockOut;
            Notes = entry.Notes;
            ManualHours = entry.ManualHours?.ToString("0.##") ?? "";
            SelectedJob = Jobs.FirstOrDefault(j => j.WorkOrderId == entry.WorkOrderId && j.ProjectId == entry.ProjectId) ?? Jobs.First();
        }
    }

    /// <summary>False when the user chose to fix a flagged entry instead of saving it.</summary>
    public bool Saved { get; private set; }

    public void Save()
    {
        Saved = false;
        if (SelectedEmployee == null) return;

        using var db = new AppDbContext();
        var entity = db.TimeClockEntries.Find(_id);
        if (entity == null) return;

        decimal? manual = decimal.TryParse(ManualHours, out var mh0) && mh0 > 0 ? mh0 : null;
        var problems = TimeClockCheck.Problems(db, SelectedEmployee.Id, ClockIn, ClockOut, manual, _id);
        if (problems.Count > 0 && System.Windows.MessageBox.Show("This entry looks wrong:\n\n- " + string.Join("\n- ", problems) + "\n\nSave it anyway?",
                "Check the times", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning) != System.Windows.MessageBoxResult.Yes)
        {
            Saved = false;
            return;
        }

        entity.EmployeeId = SelectedEmployee.Id;
        entity.ClockIn = ClockIn;
        entity.ClockOut = ClockOut;
        entity.Notes = Notes.Trim();
        entity.WorkOrderId = SelectedJob?.WorkOrderId;
        entity.ProjectId = SelectedJob?.ProjectId;
        entity.ManualHours = decimal.TryParse(ManualHours, out var h) && h > 0 ? h : null;
        db.SaveChanges();
        Saved = true;
    }
}
