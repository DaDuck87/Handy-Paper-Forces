using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class PoRow
{
    public int Id { get; init; }
    public int Number { get; init; }
    public DateTime Date { get; init; }
    public DateTime? Delivery { get; init; }
    public string Vendor { get; init; } = "";
    public string Project { get; init; } = "";
    public string Status { get; init; } = "";
    public decimal Total { get; init; }
    public decimal Paid { get; init; }
    public decimal Balance => Status == "Cancelled" ? 0 : Math.Max(0, Total - Paid);
    public bool Late { get; init; }
    public string LateText => Late ? "LATE" : "";
}

public class PurchaseOrdersViewModel : ViewModelBase
{
    public ObservableCollection<PoRow> PurchaseOrders { get; } = new();

    private PoRow? _selected;
    public PoRow? Selected { get => _selected; set => Set(ref _selected, value); }

    public string[] StatusFilters { get; } = new[] { "All", "Open" }.Concat(PurchaseOrder.Statuses).ToArray();
    private string _statusFilter = "All";
    public string StatusFilter { get => _statusFilter; set { Set(ref _statusFilter, value); Reload(); } }
    private string _search = "";
    public string Search { get => _search; set { Set(ref _search, value); Reload(); } }
    private string _summary = "";
    public string Summary { get => _summary; set => Set(ref _summary, value); }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand CreateFromShortagesCommand { get; }

    public PurchaseOrdersViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        CreateFromShortagesCommand = new RelayCommand(CreateFromShortages);
        Reload();
    }

    public void Reload()
    {
        PurchaseOrders.Clear();
        using var db = new AppDbContext();
        var paid = db.Expenses.Where(e => e.PurchaseOrderId != null).ToList()
            .GroupBy(e => e.PurchaseOrderId!.Value).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
        var q = (Search ?? "").Trim().ToLowerInvariant();
        decimal owed = 0;
        foreach (var po in db.PurchaseOrders.Include(po => po.Vendor).Include(po => po.Items).Include(po => po.Project)
                     .OrderByDescending(po => po.Number).ToList())
        {
            if (StatusFilter == "Open" && !po.IsOpen) continue;
            if (StatusFilter != "All" && StatusFilter != "Open" && po.Status != StatusFilter) continue;
            if (q.Length > 0 && !$"{po.Number} {po.Vendor?.Name} {po.Project?.Name} {po.Notes} {string.Join(" ", po.Items.Select(i => i.Description))}".ToLowerInvariant().Contains(q)) continue;
            var row = new PoRow
            {
                Id = po.Id, Number = po.Number, Date = po.Date, Delivery = po.DeliveryDate, Vendor = po.Vendor?.Name ?? "—",
                Project = po.Project?.Name ?? "", Status = po.Status, Total = po.Total, Paid = paid.TryGetValue(po.Id, out var p) ? p : 0,
                Late = po.IsOpen && po.DeliveryDate is DateTime d && d < DateTime.Today,
            };
            owed += row.Balance;
            PurchaseOrders.Add(row);
        }
        Summary = $"{PurchaseOrders.Count} purchase orders · {owed:C} owed to vendors";
    }

    private void New()
    {
        new PurchaseOrderEditWindow(null) { Owner = Application.Current.MainWindow }.ShowRecord();
        Reload();
    }

    public void Edit()
    {
        if (Selected == null) return;
        new PurchaseOrderEditWindow(Selected.Id) { Owner = Application.Current.MainWindow }.ShowRecord();
        Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete Purchase Order PO:{Selected.Number}? Payments recorded on it stay in Expenses. It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.PurchaseOrders.Find(Selected.Id);
        if (entity != null)
        {
            db.PurchaseOrders.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }

    private void CreateFromShortages()
    {
        var sug = PurchaseOrderService.Suggestions();
        if (sug.Count == 0)
        {
            MessageBox.Show("Nothing is below its reorder point (counting what's available and already on order).", "Reorder suggestions",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var list = string.Join("\n", sug.Take(15).Select(s => $"{s.Qty:0.##} x {s.Item.Label}{(s.Item.IsHouse ? " (make)" : "")}"));
        if (MessageBox.Show($"Order these?\n\n{list}{(sug.Count > 15 ? $"\n...and {sug.Count - 15} more" : "")}", "Reorder suggestions",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        MessageBox.Show(PurchaseOrderService.CreateFromShortages(sug), "Reorder suggestions", MessageBoxButton.OK, MessageBoxImage.Information);
        Reload();
    }
}
