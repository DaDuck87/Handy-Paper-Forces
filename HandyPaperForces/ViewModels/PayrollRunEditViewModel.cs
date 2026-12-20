using System;
using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class PayrollRunEditViewModel : ViewModelBase
{
    private int? _id;
    public bool IsSaved => _id != null;

    private DateTime _periodStart = DateTime.Today.AddDays(-13);
    public DateTime PeriodStart { get => _periodStart; set => Set(ref _periodStart, value); }

    private DateTime _periodEnd = DateTime.Today;
    public DateTime PeriodEnd { get => _periodEnd; set => Set(ref _periodEnd, value); }

    private DateTime _runDate = DateTime.Today;
    public DateTime RunDate { get => _runDate; set => Set(ref _runDate, value); }

    public string[] StatusOptions { get; } = { "Draft", "Finalized" };

    private string _status = "Draft";
    public string Status { get => _status; set => Set(ref _status, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public ObservableCollection<PayrollRunItemEditViewModel> Items { get; } = new();
    public decimal TotalGrossPay => Items.Sum(i => i.GrossPay);
    public decimal TotalNetPay => Items.Sum(i => i.NetPay);
    public string TotalsText => $"Gross {TotalGrossPay:C} · withheld {Items.Sum(i => i.Withheld):C} · net {TotalNetPay:C}";

    public RelayCommand GenerateCommand { get; }
    public RelayCommand FinalizeCommand { get; }

    public PayrollRunEditViewModel(int? id)
    {
        _id = id;

        using var db = new AppDbContext();
        if (id is int runId)
        {
            var run = db.PayrollRuns.Include(r => r.Items).First(r => r.Id == runId);
            PeriodStart = run.PeriodStart;
            PeriodEnd = run.PeriodEnd;
            RunDate = run.RunDate;
            Status = run.Status;
            Notes = run.Notes;

            foreach (var i in run.Items)
                Items.Add(new PayrollRunItemEditViewModel
                {
                    Id = i.Id,
                    EmployeeId = i.EmployeeId,
                    EmployeeName = i.EmployeeName,
                    HourlyRate = i.HourlyRate,
                    RegularHours = i.RegularHours,
                    OvertimeHours = i.OvertimeHours,
                    MileageReimbursement = i.MileageReimbursement,
                    FlatPay = i.FlatPay,
                    WithholdingPct = i.WithholdingPct
                });
        }

        GenerateCommand = new RelayCommand(GenerateFromTimeClock, () => Status == "Draft");
        FinalizeCommand = new RelayCommand(() => { Status = "Finalized"; Save(); }, () => IsSaved && Status == "Draft");

        // Totals follow edits to rows loaded from a saved run too, not only freshly generated ones.
        foreach (var it in Items) it.PropertyChanged += (_, _) => { OnPropertyChanged(nameof(TotalGrossPay)); OnPropertyChanged(nameof(TotalsText)); };
        Items.CollectionChanged += (_, _) => { OnPropertyChanged(nameof(TotalGrossPay)); OnPropertyChanged(nameof(TotalsText)); };
    }

    /// <summary>
    /// Pulls hours from the Time Clock and reimbursement from Mileage for every active employee
    /// within the period and (re)builds the line items. Simplification: overtime is whatever's
    /// over 40 hours for the WHOLE period, not computed per individual week -- reasonable for a
    /// weekly or biweekly pay period, which covers the common cases.
    /// </summary>
    private void GenerateFromTimeClock()
    {
        using var db = new AppDbContext();
        var employees = db.Employees.Where(e => e.Active).OrderBy(e => e.Name).ToList();

        Items.Clear();
        foreach (var emp in employees)
        {
            var hours = db.TimeClockEntries
                .Where(t => t.EmployeeId == emp.Id && (t.ClockOut != null || t.ManualHours != null)
                            && t.ClockIn.Date >= PeriodStart.Date && t.ClockIn.Date <= PeriodEnd.Date)
                .AsEnumerable()
                .Sum(t => t.Hours);

            var mileage = db.MileageEntries
                .Where(m => m.EmployeeId == emp.Id && m.Date >= PeriodStart.Date && m.Date <= PeriodEnd.Date)
                .AsEnumerable()
                .Sum(m => m.Reimbursement);

            var salaried = emp.PayType == "Salary" && emp.SalaryPerPeriod > 0;
            if (hours == 0 && mileage == 0 && !salaried) continue;

            decimal regular = Math.Min(hours, 40m);
            decimal overtime = Math.Max(hours - 40m, 0m);

            var item = new PayrollRunItemEditViewModel
            {
                EmployeeId = emp.Id,
                EmployeeName = emp.Name,
                HourlyRate = salaried ? 0 : emp.HourlyRate,
                RegularHours = salaried ? 0 : regular,
                OvertimeHours = salaried ? 0 : overtime,
                FlatPay = salaried ? emp.SalaryPerPeriod : 0,
                MileageReimbursement = mileage
            };
            item.PropertyChanged += (_, _) => { OnPropertyChanged(nameof(TotalGrossPay)); OnPropertyChanged(nameof(TotalsText)); };
            Items.Add(item);
        }
        { OnPropertyChanged(nameof(TotalGrossPay)); OnPropertyChanged(nameof(TotalsText)); }
    }

    public void Save()
    {
        using var db = new AppDbContext();
        PayrollRun entity = _id is int id
            ? db.PayrollRuns.Include(r => r.Items).First(r => r.Id == id)
            : new PayrollRun();

        entity.PeriodStart = PeriodStart;
        entity.PeriodEnd = PeriodEnd;
        entity.RunDate = RunDate;
        entity.Status = Status;
        entity.Notes = Notes.Trim();

        entity.Items.Clear();
        foreach (var i in Items)
            entity.Items.Add(new PayrollRunItem
            {
                EmployeeId = i.EmployeeId,
                EmployeeName = i.EmployeeName,
                HourlyRate = i.HourlyRate,
                RegularHours = i.RegularHours,
                OvertimeHours = i.OvertimeHours,
                MileageReimbursement = i.MileageReimbursement,
                FlatPay = i.FlatPay,
                WithholdingPct = i.WithholdingPct
            });

        bool wasNew = _id == null;
        if (wasNew) db.PayrollRuns.Add(entity);
        db.SaveChanges();
        if (wasNew) _id = entity.Id;

        GenerateCommand.RaiseCanExecuteChanged();
        FinalizeCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
    }
}
