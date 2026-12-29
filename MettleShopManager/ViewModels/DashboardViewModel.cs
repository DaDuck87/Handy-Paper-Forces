using System;
using MettleShopManager.Services;
using System.Collections.ObjectModel;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class DashboardViewModel : ViewModelBase
{
    public string WelcomeText => CurrentUser == null ? "Welcome" : $"Welcome, {CurrentUser.Username}";
    private User? CurrentUser => Services.CurrentSession.CurrentUser;

    // What the signed-in person's role may see (Team > Roles). Money from invoices needs Invoices,
    // expenses need Expenses, the tax set-aside needs the financial Overview, and so on.
    public bool ShowInvoiceMoney { get; } = Services.PageAccess.CanOpen("invoices");

    /// <summary>The dashboard cards an admin can turn on and off (key, label).</summary>
    public static readonly (string Key, string Label)[] Cards =
    {
        ("invoiced", "Invoiced this month"), ("paid", "Payments received this month"), ("expenses", "Expenses this month"),
        ("ar", "Outstanding receivables"), ("overdue", "Overdue invoices"), ("lowstock", "Parts at/below reorder point"),
        ("workorders", "Open work orders"), ("purchaseorders", "Open purchase orders"), ("tax", "Tax set aside"),
        ("reservations", "Open part reservations"), ("timeapprovals", "Time changes to approve"),
    };
    private System.Collections.Generic.HashSet<string> _hidden = new();
    private bool On(string key) => !_hidden.Contains(key);
    // Each card shows when the role can see it and the admin hasn't turned it off.
    public bool CardInvoiced => ShowInvoiceMoney && On("invoiced");
    public bool CardPaid => ShowInvoiceMoney && On("paid");
    public bool CardExpenses => ShowExpenses && On("expenses");
    public bool CardAR => ShowInvoiceMoney && On("ar");
    public bool CardOverdue => ShowInvoiceMoney && On("overdue");
    public bool CardLowStock => ShowStock && On("lowstock");
    public bool CardWorkOrders => ShowWorkOrders && On("workorders");
    public bool CardPurchaseOrders => ShowPurchaseOrders && On("purchaseorders");
    public bool CardTax => ShowTax && On("tax");
    public bool CardReservations => ShowReservations && On("reservations");
    public bool CardTimeApprovals => Services.PageAccess.CanApproveTime && On("timeapprovals");
    public int TimeChangesWaiting { get; private set; }
    public bool CanCustomize => Services.CurrentSession.IsAdmin;
    public bool ShowExpenses { get; } = Services.PageAccess.CanOpen("expenses");
    public bool ShowTax { get; } = Services.PageAccess.CanOpen("financeoverview");
    public bool ShowStock { get; } = Services.PageAccess.CanOpen("parts") || Services.PageAccess.CanOpen("stock");
    public bool ShowWorkOrders { get; } = Services.PageAccess.CanOpen("workorders");
    public bool ShowPurchaseOrders { get; } = Services.PageAccess.CanOpen("purchaseorders");
    public bool ShowReservations { get; } = Services.PageAccess.CanOpen("reservations");
    public bool ShowTasks { get; } = Services.PageAccess.CanOpen("projects") || Services.PageAccess.CanOpen("schedule");
    public bool ShowRecent => RecentDocuments.Count > 0 || Services.PageAccess.CanOpen("invoices") || Services.PageAccess.CanOpen("estimates");

    /// <summary>The signed-in person's own pay (when their user is linked to an employee), whatever their role.</summary>
    public ObservableCollection<MyPayRow> MyPay { get; } = new();
    public bool ShowMyPay => MyPay.Count > 0;

    public decimal TotalOutstandingAR { get; private set; }
    public decimal InvoicedThisMonth { get; private set; }
    public decimal PaidThisMonth { get; private set; }
    public decimal ExpensesThisMonth { get; private set; }
    public string CompanyNameUpper { get; private set; } = "";
    // Dashboard banner (admin can change it: Choose cards... > Banner).
    public const string DefaultLine1 = "Professional paperwork,";
    public const string DefaultLine2 = "without the paperwork headache.";
    public const string DefaultSubtitle = "Create documents, track money, and see your business performance.";
    public string BannerLine1 { get; private set; } = DefaultLine1;
    public string BannerLine2 { get; private set; } = DefaultLine2;
    public string BannerSubtitle { get; private set; } = DefaultSubtitle;
    public bool ShowBanner { get; private set; } = true;
    public ObservableCollection<Document> Overdue { get; } = new();
    public ObservableCollection<Document> RecentDocuments { get; } = new();
    public bool HasOverdue => ShowInvoiceMoney && Overdue.Count > 0;
    /// <summary>Old dashboard: invoices with a balance that come due within the next 7 days.</summary>
    public ObservableCollection<Document> DueSoon { get; } = new();
    public bool HasDueSoon => ShowInvoiceMoney && DueSoon.Count > 0;
    public string DueSoonTitle => $"Due in the next 7 days · {DueSoon.Count}";
    public string OverdueTitle => $"Overdue invoices · {Overdue.Count} · {Overdue.Sum(d => d.Balance):C} to collect";
    private Document? _selectedDueSoon;
    public Document? SelectedDueSoon { get => _selectedDueSoon; set => Set(ref _selectedDueSoon, value); }
    public RelayCommand RemindDueSoonCommand { get; }
    public bool HasNoDocuments => RecentDocuments.Count == 0;
    private Document? _selectedOverdue;
    public Document? SelectedOverdue { get => _selectedOverdue; set => Set(ref _selectedOverdue, value); }
    private Document? _selectedRecent;
    public Document? SelectedRecent { get => _selectedRecent; set => Set(ref _selectedRecent, value); }
    public RelayCommand OpenOverdueCommand { get; }
    public RelayCommand RemindCommand { get; }
    public int OverdueInvoiceCount { get; private set; }
    public int LowStockPartsCount { get; private set; }
    public int OpenWorkOrdersCount { get; private set; }
    public int OpenPurchaseOrdersCount { get; private set; }
    public decimal TaxSetAside { get; private set; }
    public string TaxSetAsideLabel { get; private set; } = "Set aside for taxes";
    public int OpenReservationsCount { get; private set; }

    public ObservableCollection<DashboardTaskRow> UpcomingTasks { get; } = new();

    public RelayCommand RefreshCommand { get; }

    public DashboardViewModel()
    {
        RefreshCommand = new RelayCommand(Reload);
        OpenOverdueCommand = new RelayCommand(() =>
        {
            if (SelectedOverdue == null) return;
            new Views.DocumentEditWindow(DocType.Invoice, SelectedOverdue.Id) { Owner = System.Windows.Application.Current.MainWindow }.ShowRecord();
            Reload();
        }, () => SelectedOverdue != null);
        RemindCommand = new RelayCommand(() =>
        {
            if (SelectedOverdue == null) return;
            var d = SelectedOverdue;
            var row = new AROverdueRow
            {
                DocumentId = d.Id, Number = d.Number, CustomerName = d.CustomerName, CustomerEmail = d.CustomerEmail,
                Due = d.EffectiveDue, Balance = d.Balance, DaysOverdue = (DateTime.Today - d.EffectiveDue).Days,
            };
            new Views.ReminderEmailWindow(row) { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
        }, () => SelectedOverdue != null);
        RemindDueSoonCommand = new RelayCommand(() =>
        {
            if (SelectedDueSoon is not Document d) return;
            var row = new AROverdueRow
            {
                DocumentId = d.Id, Number = d.Number, CustomerName = d.CustomerName, CustomerEmail = d.CustomerEmail,
                Due = d.EffectiveDue, Balance = d.Balance, DaysOverdue = 0,
            };
            new Views.ReminderEmailWindow(row) { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
        }, () => SelectedDueSoon != null);
        Reload();
    }

    public void OpenDueSoon()
    {
        if (SelectedDueSoon == null) return;
        new Views.DocumentEditWindow(DocType.Invoice, SelectedDueSoon.Id) { Owner = System.Windows.Application.Current.MainWindow }.ShowRecord();
        Reload();
    }

    public void OpenRecent()
    {
        if (SelectedRecent == null) return;
        new Views.DocumentEditWindow(SelectedRecent.Type, SelectedRecent.Id) { Owner = System.Windows.Application.Current.MainWindow }.ShowRecord();
        Reload();
    }

    public void Reload()
    {
        using var db = new AppDbContext();
        var today = DateTime.Today;

        // Only document types the role can open (estimates, invoices, ...); none at all without those pages.
        bool canDocs = Services.PageAccess.CanOpen("documents"), canEstimates = Services.PageAccess.CanOpenRecord("Estimate");
        var allDocs = db.Documents.Include(d => d.Items).Include(d => d.Payments).ToList()
            .Where(d => d.Type == DocType.Invoice ? ShowInvoiceMoney : d.Type == DocType.Estimate ? canEstimates : canDocs)
            .ToList();
        var allInvoices = allDocs.Where(d => d.Type == DocType.Invoice).ToList();
        var invoices = allInvoices.Where(d => d.Balance > 0).ToList();
        TotalOutstandingAR = invoices.Sum(d => d.Balance);
        OverdueInvoiceCount = invoices.Count(d => d.IsOverdue);
        InvoicedThisMonth = allInvoices.Where(d => d.Date.Year == today.Year && d.Date.Month == today.Month).Sum(d => d.Total);
        PaidThisMonth = allInvoices.SelectMany(d => d.Payments).Where(p => p.Date.Year == today.Year && p.Date.Month == today.Month).Sum(p => p.Amount);
        ExpensesThisMonth = db.Expenses.Where(e => e.Date.Year == today.Year && e.Date.Month == today.Month).AsEnumerable().Sum(e => e.Amount);
        var company = db.Companies.Find(1);
        CompanyNameUpper = (string.IsNullOrWhiteSpace(company?.BannerLabel) ? company?.Name ?? "Handy Force LLC" : company!.BannerLabel).ToUpperInvariant();
        static string Or(string? v, string d) => string.IsNullOrWhiteSpace(v) ? d : v.Trim();
        BannerLine1 = Or(company?.BannerLine1, DefaultLine1);
        BannerLine2 = company != null && company.BannerLine2 == "-" ? "" : Or(company?.BannerLine2, DefaultLine2);
        BannerSubtitle = company != null && company.BannerSubtitle == "-" ? "" : Or(company?.BannerSubtitle, DefaultSubtitle);
        ShowBanner = company?.BannerHidden != true;
        foreach (var n in new[] { nameof(BannerLine1), nameof(BannerLine2), nameof(BannerSubtitle), nameof(ShowBanner) }) OnPropertyChanged(n);
        TimeChangesWaiting = db.TimeChanges.Count(c => c.Status == TimeChange.Pending);
        _hidden = (company?.DashboardHidden ?? "").Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries).ToHashSet();
        foreach (var n in new[] { nameof(CardInvoiced), nameof(CardPaid), nameof(CardExpenses), nameof(CardAR), nameof(CardOverdue), nameof(CardLowStock),
                     nameof(CardWorkOrders), nameof(CardPurchaseOrders), nameof(CardTax), nameof(CardReservations), nameof(CardTimeApprovals), nameof(TimeChangesWaiting) })
            OnPropertyChanged(n);
        Overdue.Clear();
        foreach (var d in invoices.Where(d => d.IsOverdue).OrderBy(d => d.EffectiveDue)) Overdue.Add(d);
        DueSoon.Clear();
        foreach (var d in invoices.Where(d => d.EffectiveDue >= today && d.EffectiveDue <= today.AddDays(7)).OrderBy(d => d.EffectiveDue)) DueSoon.Add(d);
        RecentDocuments.Clear();
        foreach (var d in allDocs.OrderByDescending(d => d.Date).ThenByDescending(d => d.Id).Take(8)) RecentDocuments.Add(d);

        LowStockPartsCount = db.Parts.Count(p => p.ReorderPoint > 0 && p.QuantityOnHand <= p.ReorderPoint);

        OpenWorkOrdersCount = db.WorkOrders.Count(w => w.Status != "Completed" && w.Status != "Cancelled");

        OpenPurchaseOrdersCount = db.PurchaseOrders.Count(po => po.Status != "Received" && po.Status != "Cancelled" && po.Status != "Closed");

        // Tax set-aside: Settings > General "% of net cash" applied to this year's cash in minus expenses.
        var yearStart = new DateTime(today.Year, 1, 1);
        var cashIn = db.Payments.Where(p => p.Date >= yearStart).AsEnumerable().Sum(p => p.Amount);
        var cashOut = db.Expenses.Where(e => e.Date >= yearStart).AsEnumerable().Sum(e => e.Amount);
        var pct = db.Companies.AsEnumerable().Select(c => c.TaxSetAsidePct).FirstOrDefault();
        TaxSetAside = Math.Max(0, cashIn - cashOut) * pct / 100m;
        TaxSetAsideLabel = $"Set aside for taxes ({pct:0.#}% of {today.Year} net cash)";

        OpenReservationsCount = db.PartReservations.Count(r => r.Status == "Open");

        UpcomingTasks.Clear();
        var weekOut = today.AddDays(7);
        var tasks = db.ProjectTasks.Include(t => t.Project)
            .Where(t => t.StartDate >= today && t.StartDate <= weekOut)
            .OrderBy(t => t.StartDate)
            .ToList();
        if (!ShowTasks) tasks.Clear();
        foreach (var t in tasks)
            UpcomingTasks.Add(new DashboardTaskRow
            {
                ProjectName = t.Project?.Name ?? "",
                TaskName = t.Name,
                StartDate = t.StartDate,
                EndDate = t.EndDate
            });

        OnPropertyChanged(nameof(TotalOutstandingAR));
        OnPropertyChanged(nameof(InvoicedThisMonth));
        OnPropertyChanged(nameof(PaidThisMonth));
        OnPropertyChanged(nameof(ExpensesThisMonth));
        OnPropertyChanged(nameof(CompanyNameUpper));
        OnPropertyChanged(nameof(HasOverdue));
        OnPropertyChanged(nameof(HasDueSoon)); OnPropertyChanged(nameof(DueSoonTitle)); OnPropertyChanged(nameof(OverdueTitle));
        OnPropertyChanged(nameof(HasNoDocuments));
        OnPropertyChanged(nameof(OverdueInvoiceCount));
        OnPropertyChanged(nameof(LowStockPartsCount));
        OnPropertyChanged(nameof(OpenWorkOrdersCount));
        OnPropertyChanged(nameof(OpenPurchaseOrdersCount));
        OnPropertyChanged(nameof(TaxSetAside));
        OnPropertyChanged(nameof(TaxSetAsideLabel));
        OnPropertyChanged(nameof(OpenReservationsCount));

        // My pay: the last few payroll runs this person was paid in (finalized or draft).
        MyPay.Clear();
        if (Services.CurrentSession.CurrentUser?.EmployeeId is int empId)
            foreach (var i in db.PayrollRunItems.Include(i => i.PayrollRun).Where(i => i.EmployeeId == empId).ToList()
                         .OrderByDescending(i => i.PayrollRun!.PeriodEnd).Take(6))
                MyPay.Add(new MyPayRow
                {
                    Period = $"{i.PayrollRun!.PeriodStart:d} - {i.PayrollRun.PeriodEnd:d}", Status = i.PayrollRun.Status,
                    Hours = i.RegularHours + i.OvertimeHours, Gross = i.GrossPay, Withheld = i.Withheld, Net = i.NetPay,
                });
        OnPropertyChanged(nameof(ShowMyPay));
        OnPropertyChanged(nameof(ShowRecent));
    }
}

public class MyPayRow
{
    public string Period { get; set; } = "";
    public string Status { get; set; } = "";
    public decimal Hours { get; set; }
    public decimal Gross { get; set; }
    public decimal Withheld { get; set; }
    public decimal Net { get; set; }
}
