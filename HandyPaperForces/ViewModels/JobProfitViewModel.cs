using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

/// <summary>
/// Profit per client: invoiced total (all Invoices for that client) minus expenses total (all
/// Expenses tied to that client, billed or not). "Job" in this app doesn't have its own stable
/// record -- Document.Job is a free-text field per document -- so Client is the stable grouping
/// key for a profit report across everything billed to them.
/// </summary>
public class JobProfitViewModel : ViewModelBase
{
    public ObservableCollection<JobProfitRow> Rows { get; } = new();

    public decimal GrandInvoiced => Rows.Sum(r => r.TotalInvoiced);
    public decimal GrandExpenses => Rows.Sum(r => r.TotalExpenses);
    public decimal GrandProfit => GrandInvoiced - GrandExpenses;

    public RelayCommand RefreshCommand { get; }

    public JobProfitViewModel()
    {
        RefreshCommand = new RelayCommand(Reload);
        Reload();
    }

    public void Reload()
    {
        Rows.Clear();
        using var db = new AppDbContext();

        var clients = db.Clients.ToList();

        // Pull each invoice's Items into memory first, then sum Qty*Rate client-side -- SQLite's
        // EF Core provider can't translate a Sum() over decimal into SQL, so this must not run
        // as part of the database query itself.
        var invoicedQuery = db.Documents
            .Include(d => d.Items)
            .Where(d => d.Type == DocType.Invoice && d.ClientId != null)
            .ToList()
            .Select(d => new { ClientId = d.ClientId!.Value, Total = d.Items.Sum(i => i.Qty * i.Rate) })
            .ToList();
        var invoicesByClient = invoicedQuery
            .GroupBy(x => x.ClientId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Total));

        var expensesByClient = db.Expenses
            .Where(e => e.ClientId != null)
            .ToList()
            .GroupBy(e => e.ClientId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));

        foreach (var client in clients)
        {
            bool hasInvoiced = invoicesByClient.TryGetValue(client.Id, out var invoiced);
            bool hasExpenses = expensesByClient.TryGetValue(client.Id, out var expenses);
            if (!hasInvoiced && !hasExpenses) continue;

            Rows.Add(new JobProfitRow
            {
                ClientName = client.Company,
                TotalInvoiced = invoiced,
                TotalExpenses = expenses
            });
        }

        OnPropertyChanged(nameof(GrandInvoiced));
        OnPropertyChanged(nameof(GrandExpenses));
        OnPropertyChanged(nameof(GrandProfit));
    }
}
