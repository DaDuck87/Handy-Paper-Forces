using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class TimeLogRow
{
    public TimeClockEntry Entry { get; init; } = null!;
    public DateTime Date => Entry.ClockIn.Date;
    public string Employee => Entry.Employee?.Name ?? "Removed employee";
    public string Job { get; init; } = "";
    public string HoursText => Entry.IsOpen ? $"Clocked in {Entry.ClockIn:t}" : Entry.Hours.ToString("0.00");
    public decimal Cost { get; init; }
    public string Note => Entry.Notes;
    /// <summary>A change to this entry that the financial team hasn't decided on yet.</summary>
    public string Waiting { get; init; } = "";
}

public class JobHoursRow
{
    public string Job { get; init; } = "";
    public string Project { get; init; } = "";
    public int People { get; init; }
    public decimal Hours { get; init; }
    public decimal Cost { get; init; }
}

/// <summary>The old app's Time Clock: clock in against a job, add hours by hand, hours by job, last 7 days.</summary>
public class TimeClockViewModel : ViewModelBase
{
    /// <summary>Managers and Admin work with everyone's time. Everyone else sees their own and clocks only themselves in and out.</summary>
    public bool CanManage { get; } = PageAccess.CanManageTime;

    public ObservableCollection<Employee> Employees { get; } = new();
    private Employee? _selectedEmployee;
    public Employee? SelectedEmployee
    {
        get => _selectedEmployee;
        set { Set(ref _selectedEmployee, value); OnPropertyChanged(nameof(SelectedEmployeeStatus)); }
    }

    public ObservableCollection<JobOption> Jobs { get; } = new();
    private JobOption? _selectedJob;
    public JobOption? SelectedJob { get => _selectedJob; set => Set(ref _selectedJob, value); }

    private DateTime _manualDate = DateTime.Today;
    public DateTime ManualDate { get => _manualDate; set => Set(ref _manualDate, value); }
    private string _manualHours = "";
    public string ManualHours { get => _manualHours; set => Set(ref _manualHours, value); }

    public string SelectedEmployeeStatus
    {
        get
        {
            if (SelectedEmployee == null) return CanManage ? "" : "Your sign-in isn't linked to an employee yet. Ask an Admin to link it under Team > Users.";
            using var db = new AppDbContext();
            var open = TimeChangeService.ClockedIn(db).Any(t => t.EmployeeId == SelectedEmployee.Id);
            return open ? "Currently clocked in" : "Currently clocked out";
        }
    }

    public ObservableCollection<TimeLogRow> Entries { get; } = new();
    public ObservableCollection<JobHoursRow> HoursByJob { get; } = new();
    public List<(string Label, decimal Value)> LastSevenDays { get; private set; } = new();
    public event Action? Reloaded;
    public string HoursByJobTitle => $"Hours by work order / project · {DateTime.Today.Year}";

    private TimeLogRow? _selected;
    public TimeLogRow? Selected { get => _selected; set => Set(ref _selected, value); }

    public RelayCommand ClockInCommand { get; }
    public RelayCommand ClockOutCommand { get; }
    public RelayCommand AddManualCommand { get; }
    public RelayCommand ClockOutSelectedCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand CancelChangeCommand { get; }

    /// <summary>Changes to recorded time: the waiting ones, and those decided in the last two weeks.</summary>
    public ObservableCollection<TimeChange> Changes { get; } = new();
    private TimeChange? _selectedChange;
    public TimeChange? SelectedChange { get => _selectedChange; set => Set(ref _selectedChange, value); }
    public bool HasChanges => Changes.Count > 0;

    public TimeClockViewModel()
    {
        ClockInCommand = new RelayCommand(ClockIn, () => SelectedEmployee != null && SelectedEmployeeStatus != "Currently clocked in");
        ClockOutCommand = new RelayCommand(ClockOut, () => SelectedEmployee != null && SelectedEmployeeStatus == "Currently clocked in");
        AddManualCommand = new RelayCommand(AddManual, () => CanManage && SelectedEmployee != null);
        ClockOutSelectedCommand = new RelayCommand(() =>
        {
            if (!CanManage || Selected == null || !Selected.Entry.IsOpen) return;
            using var db = new AppDbContext();
            var t = db.TimeClockEntries.Find(Selected.Entry.Id);
            if (t != null) { t.ClockOut = DateTime.Now; db.SaveChanges(); }
            Reload();
        }, () => CanManage && Selected?.Entry.IsOpen == true);
        EditCommand = new RelayCommand(Edit, () => CanManage && Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => CanManage && Selected != null);
        CancelChangeCommand = new RelayCommand(CancelChange, () => CanManage && SelectedChange?.Status == TimeChange.Pending);
        Reload();
    }

    public void Reload()
    {
        var keepEmp = SelectedEmployee?.Id;
        Employees.Clear(); Entries.Clear(); HoursByJob.Clear(); Jobs.Clear();
        using var db = new AppDbContext();
        var me = CurrentSession.CurrentUser?.EmployeeId;
        foreach (var e in db.Employees.Where(e => e.Active && (CanManage || e.Id == me)).OrderBy(e => e.Name).ToList()) Employees.Add(e);
        _selectedEmployee = Employees.FirstOrDefault(e => e.Id == keepEmp) ?? Employees.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedEmployee));
        foreach (var j in JobOption.Load(db)) Jobs.Add(j);
        _selectedJob ??= Jobs.FirstOrDefault();
        if (_selectedJob != null) _selectedJob = Jobs.FirstOrDefault(j => j.WorkOrderId == _selectedJob.WorkOrderId && j.ProjectId == _selectedJob.ProjectId) ?? Jobs.First();
        OnPropertyChanged(nameof(SelectedJob));

        var all = db.TimeClockEntries.Include(t => t.Employee).Include(t => t.Project)
            .Include(t => t.WorkOrder).ThenInclude(w => w!.Client).Include(t => t.WorkOrder).ThenInclude(w => w!.Project).ToList();
        var rates = LaborCostService.BuildRates(all, db.WorkOrders.ToList(), db.Companies.Find(1) ?? new Company());
        if (!CanManage) all = all.Where(t => t.EmployeeId == me).ToList();   // after the rates, which depend on everyone's entries
        decimal Rate(TimeClockEntry t) => rates.TryGetValue(t.Id, out var r) ? r : 0;

        var twoWeeks = DateTime.Now.AddDays(-14);
        Changes.Clear();
        foreach (var c in db.TimeChanges.Where(c => c.Status == TimeChange.Pending || (c.DecidedAt >= twoWeeks && c.Status != TimeChange.Replaced)).ToList()
                     .Where(c => CanManage || (me != null && (c.OldEmployeeId == me || c.NewEmployeeId == me)))
                     .OrderBy(c => c.Status == TimeChange.Pending ? 0 : 1).ThenByDescending(c => c.RequestedAt))
            Changes.Add(c);
        OnPropertyChanged(nameof(HasChanges));
        var waiting = Changes.Where(c => c.Status == TimeChange.Pending && c.EntryId != null).ToDictionary(c => c.EntryId!.Value,
            c => c.Kind == TimeChange.Delete ? "Delete waiting for approval" : "Edit waiting for approval");

        foreach (var t in all.OrderByDescending(t => t.ClockIn).Take(300))
            Entries.Add(new TimeLogRow { Entry = t, Waiting = waiting.GetValueOrDefault(t.Id, ""), Job = LaborCostService.JobLabel(t), Cost = Math.Round(t.Hours * Rate(t), 2, System.MidpointRounding.AwayFromZero) });

        var year = DateTime.Today.Year;
        foreach (var g in all.Where(t => t.Hours > 0 && t.ClockIn.Year == year).GroupBy(t => LaborCostService.JobLabel(t))
                     .OrderByDescending(g => g.Sum(t => t.Hours)))
            HoursByJob.Add(new JobHoursRow
            {
                Job = g.Key,
                Project = g.Select(t => t.Project?.Name ?? t.WorkOrder?.Project?.Name).FirstOrDefault(n => n != null) ?? "—",
                People = g.Select(t => t.EmployeeId).Distinct().Count(),
                Hours = Math.Round(g.Sum(t => t.Hours), 2, System.MidpointRounding.AwayFromZero),
                Cost = Math.Round(g.Sum(t => t.Hours * Rate(t)), 2, System.MidpointRounding.AwayFromZero),
            });

        var since = DateTime.Today.AddDays(-6);
        LastSevenDays = all.Where(t => t.Hours > 0 && t.ClockIn.Date >= since)
            .GroupBy(t => t.Employee?.Name ?? "Removed employee")
            .Select(g => (g.Key, Math.Round(g.Sum(t => t.Hours), 2, System.MidpointRounding.AwayFromZero))).OrderByDescending(x => x.Item2).ToList();

        OnPropertyChanged(nameof(SelectedEmployeeStatus));
        Reloaded?.Invoke();
    }

    private void ClockIn()
    {
        if (SelectedEmployee == null) return;
        using var db = new AppDbContext();
        if (TimeChangeService.ClockedIn(db).Any(t => t.EmployeeId == SelectedEmployee.Id))
        {
            MessageBox.Show($"{SelectedEmployee.Name} is already clocked in. Clock out first.", "Already clocked in",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        db.TimeClockEntries.Add(new TimeClockEntry
        {
            EmployeeId = SelectedEmployee.Id, ClockIn = DateTime.Now,
            WorkOrderId = SelectedJob?.WorkOrderId, ProjectId = SelectedJob?.ProjectId,
        });
        db.SaveChanges();
        Reload();
    }

    private void ClockOut()
    {
        if (SelectedEmployee == null) return;
        using var db = new AppDbContext();
        var open = TimeChangeService.ClockedIn(db)
            .Where(t => t.EmployeeId == SelectedEmployee.Id)
            .OrderByDescending(t => t.ClockIn).FirstOrDefault();
        if (open == null) return;
        open.ClockOut = DateTime.Now;
        db.SaveChanges();
        Reload();
    }

    private void AddManual()
    {
        if (!CanManage) return;
        if (SelectedEmployee == null || !decimal.TryParse(ManualHours, out var h) || h <= 0)
        {
            MessageBox.Show("Pick an employee and enter the hours.", "Add hours", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var day = ManualDate.Date.AddHours(8);
        var problem = TimeChangeService.RequestAdd(new TimeValues(SelectedEmployee.Id, day, day, h, SelectedJob?.WorkOrderId, SelectedJob?.ProjectId, ""));
        if (problem == null) ManualHours = "";
        Reload();
        Tell(problem, "Add hours");
    }

    private void Edit()
    {
        if (!CanManage || Selected == null) return;
        var win = new TimeClockEntryEditWindow(Selected.Entry.Id);
        if (win.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (!CanManage || Selected == null) return;
        if (TextPromptWindow.Ask(null, "Delete time entry", TimeChangeService.DeletePrompt, "Send for approval") is not string why) return;
        var problem = TimeChangeService.RequestDelete(Selected.Entry.Id, why);
        Reload();
        Tell(problem, "Delete time entry");
    }

    private void CancelChange()
    {
        if (!CanManage || SelectedChange == null) return;
        if (MessageBox.Show("Cancel this change? The hours stay as they are now.", "Cancel change", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var problem = TimeChangeService.Cancel(SelectedChange.Id);
        Reload();
        if (problem != null) Tell(problem, "Cancel change");
    }

    private static void Tell(string? problem, string title) =>
        MessageBox.Show(problem ?? TimeChangeService.SentText, title, MessageBoxButton.OK, problem == null ? MessageBoxImage.Information : MessageBoxImage.Warning);
}
