using System;
using System.Collections.ObjectModel;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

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
    public string Status
    {
        get => _status;
        set { if (Set(ref _status, value)) { OnPropertyChanged(nameof(IsFinalized)); OnPropertyChanged(nameof(IsEditable)); } }
    }

    /// <summary>A finalized run is locked: nothing in it can change until an Admin reopens it (which is logged).</summary>
    public bool IsFinalized => Status == "Finalized";
    public bool IsEditable => !IsFinalized;
    public RelayCommand ReopenCommand { get; }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public ObservableCollection<PayrollRunItemEditViewModel> Items { get; } = new();
    public decimal TotalGrossPay => Items.Sum(i => i.GrossPay);
    public decimal TotalNetPay => Items.Sum(i => i.NetPay);
    public string TotalsText => $"Gross {TotalGrossPay:C} · withheld {Items.Sum(i => i.Withheld):C} · net {TotalNetPay:C}";

    /// <summary>How overtime is counted, with the pay week the financial team picked.</summary>
    public string OvertimeText { get; } = $"Overtime is anything over 40 hours in a pay week ({Services.PayrollHours.WeekText(Services.PayrollHours.WeekStart())}).";

    public RelayCommand GenerateCommand { get; }
    public RelayCommand FinalizeCommand { get; }

    public PayrollRunEditViewModel(int? id)
    {
        _id = id;
        RememberVersion<PayrollRun>(_id);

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
        FinalizeCommand = new RelayCommand(() =>
        {
            if (System.Windows.MessageBox.Show(WaitingNote() + "Finalize this payroll run? After that it is locked; only an Admin can reopen it.", "Finalize",
                    System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question) != System.Windows.MessageBoxResult.Yes) return;
            Status = "Finalized";
            if (!Save(allowFinalized: true)) Status = "Draft";
        }, () => IsSaved && Status == "Draft");
        ReopenCommand = new RelayCommand(Reopen, () => IsSaved && IsFinalized);

        // Totals follow edits to rows loaded from a saved run too, not only freshly generated ones.
        foreach (var it in Items) it.PropertyChanged += (_, _) => { OnPropertyChanged(nameof(TotalGrossPay)); OnPropertyChanged(nameof(TotalsText)); };
        Items.CollectionChanged += (_, _) => { OnPropertyChanged(nameof(TotalGrossPay)); OnPropertyChanged(nameof(TotalsText)); };
    }

    /// <summary>
    /// Pulls hours from the Time Clock and reimbursement from Mileage for every active employee
    /// within the period and (re)builds the line items. Overtime is counted per pay week (see
    /// Services.PayrollHours). Runs already saved keep their hours until generated again.
    /// </summary>
    private void GenerateFromTimeClock()
    {
        using var db = new AppDbContext();
        if (WaitingNote() is { Length: > 0 } note)
            System.Windows.MessageBox.Show(note + "Once they're approved or rejected, generate again to pick them up.", "Time changes waiting",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
        var employees = db.Employees.Where(e => e.Active).OrderBy(e => e.Name).ToList();

        // From the start of the pay week the period begins in: hours before the period count toward that week's 40.
        var payWeek = Services.PayrollHours.WeekStart();
        var weekStart = Services.PayrollHours.WeekOf(PeriodStart, payWeek);

        Items.Clear();
        foreach (var emp in employees)
        {
            var time = db.TimeClockEntries
                .Where(t => t.EmployeeId == emp.Id && (t.ClockOut != null || t.ManualHours != null)
                            && t.ClockIn.Date >= weekStart && t.ClockIn.Date <= PeriodEnd.Date)
                .ToList();
            var (regular, overtime) = Services.PayrollHours.Split(time, PeriodStart, PeriodEnd, payWeek);

            var mileage = db.MileageEntries
                .Where(m => m.EmployeeId == emp.Id && m.Date >= PeriodStart.Date && m.Date <= PeriodEnd.Date)
                .AsEnumerable()
                .Sum(m => m.Reimbursement);

            var salaried = emp.PayType == "Salary" && emp.SalaryPerPeriod > 0;
            if (regular + overtime == 0 && mileage == 0 && !salaried) continue;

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

    /// <summary>Time changes in this pay period that nobody has approved yet: payroll uses the hours as recorded.</summary>
    private string WaitingNote()
    {
        using var db = new AppDbContext();
        var n = Services.TimeChangeService.WaitingIn(db, PeriodStart, PeriodEnd);
        return n == 0 ? "" : $"{n} time change{(n == 1 ? " is" : "s are")} waiting for approval in this pay period (Financial > Time Approvals). Payroll uses the hours without {(n == 1 ? "it" : "them")}.\n\n";
    }

    private void Reopen()
    {
        if (!Services.CurrentSession.RequireAdmin("reopen a finalized payroll run")) return;
        if (System.Windows.MessageBox.Show("Reopen this finalized payroll run for changes? This is written to the Activity log.", "Reopen payroll run",
                System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning) != System.Windows.MessageBoxResult.Yes) return;
        using var db = new AppDbContext();
        var run = db.PayrollRuns.Find(_id);
        if (run == null) return;
        if (!VersionOk(db, run, "payroll run")) return;
        run.Status = "Draft";
        db.SaveChanges();
        VersionSaved(run);
        AppDbContext.LogActivity(AppDbContext.CurrentUserName, $"Reopened finalized payroll run {PeriodStart:d} - {PeriodEnd:d}");
        Status = "Draft";
        FinalizeCommand.RaiseCanExecuteChanged();
        ReopenCommand.RaiseCanExecuteChanged();
        GenerateCommand.RaiseCanExecuteChanged();
    }

    public bool Save() => Save(allowFinalized: false);

    private bool Save(bool allowFinalized)
    {
        // Saved as Finalized already? Then it's locked (the Finalize button itself is the one exception).
        if (_id != null && !allowFinalized)
        {
            using var chk = new AppDbContext();
            if (chk.PayrollRuns.Where(r => r.Id == _id).Select(r => r.Status).FirstOrDefault() == "Finalized")
            {
                System.Windows.MessageBox.Show("This payroll run is finalized, so it's locked. An Admin can reopen it to make changes.",
                    "Payroll run locked", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                return false;
            }
        }
        using var db = new AppDbContext();
        PayrollRun entity = _id is int id
            ? db.PayrollRuns.Include(r => r.Items).First(r => r.Id == id)
            : new PayrollRun();
        if (!VersionOk(db, entity, "payroll run")) return false;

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
        db.SaveChanges(); VersionSaved(entity);
        if (wasNew) _id = entity.Id;

        GenerateCommand.RaiseCanExecuteChanged();
        FinalizeCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
        VersionSaved(entity);
        FinalizeCommand.RaiseCanExecuteChanged();
        ReopenCommand.RaiseCanExecuteChanged();
        return true;
    }
}
