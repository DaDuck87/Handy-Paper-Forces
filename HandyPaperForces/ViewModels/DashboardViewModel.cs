using System;
using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class DashboardViewModel : ViewModelBase
{
    public string WelcomeText => CurrentUser == null ? "Welcome" : $"Welcome, {CurrentUser.Username}";
    private User? CurrentUser => Services.CurrentSession.CurrentUser;

    public decimal TotalOutstandingAR { get; private set; }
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
        Reload();
    }

    public void Reload()
    {
        using var db = new AppDbContext();
        var today = DateTime.Today;

        var invoices = db.Documents.Include(d => d.Items).Include(d => d.Payments)
            .Where(d => d.Type == DocType.Invoice).AsEnumerable().Where(d => d.Balance > 0).ToList();
        TotalOutstandingAR = invoices.Sum(d => d.Balance);
        OverdueInvoiceCount = invoices.Count(d => d.Due.HasValue && d.Due.Value < today);

        LowStockPartsCount = db.Parts.Count(p => p.ReorderPoint > 0 && p.QuantityOnHand <= p.ReorderPoint);

        OpenWorkOrdersCount = db.WorkOrders.Count(w => w.Status != "Completed" && w.Status != "Cancelled");

        OpenPurchaseOrdersCount = db.PurchaseOrders.Count(po => po.Status != "Received");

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
        foreach (var t in tasks)
            UpcomingTasks.Add(new DashboardTaskRow
            {
                ProjectName = t.Project?.Name ?? "",
                TaskName = t.Name,
                StartDate = t.StartDate,
                EndDate = t.EndDate
            });

        OnPropertyChanged(nameof(TotalOutstandingAR));
        OnPropertyChanged(nameof(OverdueInvoiceCount));
        OnPropertyChanged(nameof(LowStockPartsCount));
        OnPropertyChanged(nameof(OpenWorkOrdersCount));
        OnPropertyChanged(nameof(OpenPurchaseOrdersCount));
        OnPropertyChanged(nameof(TaxSetAside));
        OnPropertyChanged(nameof(TaxSetAsideLabel));
        OnPropertyChanged(nameof(OpenReservationsCount));
    }
}
