using System;
using System.Collections.ObjectModel;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;

namespace MettleShopManager.ViewModels;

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

    private string _reason = "";
    /// <summary>Why the time is being changed, for the financial team.</summary>
    public string Reason { get => _reason; set => Set(ref _reason, value); }

    /// <summary>Said at the top when this entry already has a change waiting: the window then shows that change.</summary>
    public string WaitingText { get; } = "";
    public bool HasWaiting => WaitingText != "";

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
            int? wo = entry.WorkOrderId, proj = entry.ProjectId;
            var c = db.TimeChanges.FirstOrDefault(c => c.EntryId == id && c.Status == TimeChange.Pending);
            if (c?.Kind == TimeChange.Edit)
            {
                SelectedEmployee = Employees.FirstOrDefault(e => e.Id == c.NewEmployeeId) ?? SelectedEmployee;
                ClockIn = c.NewClockIn ?? ClockIn; ClockOut = c.NewClockOut; Notes = c.NewNotes; Reason = c.Reason;
                ManualHours = c.NewManualHours?.ToString("0.##") ?? "";
                wo = c.NewWorkOrderId; proj = c.NewProjectId;
                WaitingText = $"This shows a change by {c.RequestedBy} that is waiting for approval. Recorded now: {c.Before}. Sending again replaces it.";
            }
            else if (c?.Kind == TimeChange.Delete)
                WaitingText = $"{c.RequestedBy} asked to delete this entry, and that is waiting for approval. Sending a change replaces it.";
            SelectedJob = Jobs.FirstOrDefault(j => j.WorkOrderId == wo && j.ProjectId == proj) ?? Jobs.First();
        }
    }

    /// <summary>False when the user chose to fix a flagged entry instead of saving it.</summary>
    public bool Saved { get; private set; }

    public void Save()
    {
        Saved = false;
        if (SelectedEmployee == null) return;

        using var db = new AppDbContext();
        decimal? manual = decimal.TryParse(ManualHours, out var mh0) && mh0 > 0 ? mh0 : null;
        var problems = TimeClockCheck.Problems(db, SelectedEmployee.Id, ClockIn, ClockOut, manual, _id);
        if (problems.Count > 0 && System.Windows.MessageBox.Show("This entry looks wrong:\n\n- " + string.Join("\n- ", problems) + "\n\nSend it for approval anyway?",
                "Check the times", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning) != System.Windows.MessageBoxResult.Yes)
        {
            Saved = false;
            return;
        }

        var problem = TimeChangeService.RequestEdit(_id, new TimeValues(SelectedEmployee.Id, ClockIn, ClockOut, manual,
            SelectedJob?.WorkOrderId, SelectedJob?.ProjectId, Notes.Trim()), Reason, out var sent);
        if (problem != null || sent)
            System.Windows.MessageBox.Show(problem ?? TimeChangeService.SentText, "Edit time clock entry", System.Windows.MessageBoxButton.OK,
                problem == null ? System.Windows.MessageBoxImage.Information : System.Windows.MessageBoxImage.Warning);
        Saved = problem == null;
    }
}
