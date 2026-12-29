using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.Win32;

namespace MettleShopManager.Views;

public class TxRow
{
    public DateTime Date { get; init; }
    public string Type { get; init; } = "";
    public string Part { get; init; } = "";
    public decimal Qty { get; init; }
    public string Location { get; init; } = "";
    public decimal UnitCost { get; init; }
    public string Reference { get; init; } = "";
    public string Notes { get; init; } = "";
    public string User { get; init; } = "";
}

public class BackorderRow
{
    public int Id { get; init; }
    public DateTime Date { get; init; }
    public string Part { get; init; } = "";
    public decimal Qty { get; init; }
    public decimal OriginalQty { get; init; }
    public decimal OnHand { get; init; }
    public string Reference { get; init; } = "";
    public string Notes { get; init; } = "";
    public string Status { get; init; } = "";
    public string User { get; init; } = "";
}

/// <summary>Inventory: stock by location, value, reorder suggestions and the full transaction history.</summary>
public partial class StockView : UserControl
{
    private List<StockItem> _items = new();
    private List<TxRow> _tx = new();
    private List<TxRow> _txVisible = new();
    private List<BackorderRow> _backorders = new();

    public StockView()
    {
        InitializeComponent();
        TxTypeBox.ItemsSource = new[] { "All types" }.Concat(InventoryTransaction.Types).Concat(new[] { "Receive", "Use", "Adjust", "Build" }).ToList();
        TxTypeBox.SelectedIndex = 0;
        Load();
    }

    private void Load()
    {
        using var db = new AppDbContext();
        var calc = new StockCalculator(db);
        _items = calc.Items.Values.Where(i => i.Active).OrderBy(i => i.IsHouse).ThenBy(i => i.Number).ToList();
        var labels = calc.Items.Values.ToDictionary(i => i.Key, i => i.Label);
        _tx = db.InventoryTransactions.OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToList().Select(t => new TxRow
        {
            Date = t.Date, Type = t.Type, Qty = t.QuantityChange, Location = t.Location, UnitCost = t.UnitCost, Reference = t.Reference,
            Notes = t.Notes, User = t.User,
            Part = labels.TryGetValue(t.PartId is int p ? "P" + p : "H" + t.HousePartId, out var l) ? l : "(deleted part)",
        }).ToList();

        _backorders = db.Backorders.OrderByDescending(b => b.Date).ThenByDescending(b => b.Id).ToList().Select(b =>
        {
            var key = b.PartId is int p ? "P" + p : "H" + b.HousePartId;
            return new BackorderRow
            {
                Id = b.Id, Date = b.Date, Qty = b.Qty, OriginalQty = b.OriginalQty, Reference = b.Reference, Notes = b.Notes,
                Status = b.Status, User = b.User,
                Part = labels.TryGetValue(key, out var l) ? l : "(deleted part)",
                OnHand = calc.Items.TryGetValue(key, out var it) ? it.OnHand : 0,
            };
        }).ToList();
        var openBo = _backorders.Count(b => b.Status == "Open");
        BackorderTab.Header = openBo > 0 ? $"Backorders ({openBo})" : "Backorders";

        Metrics.Children.Clear();
        AddMetric(_items.Sum(i => i.Value).ToString("C"), "Inventory value");
        AddMetric(_items.Count.ToString(), "Active items");
        AddMetric(_items.Count(i => i.SuggestedQty > 0).ToString(), "Need reordering");
        AddMetric(_items.Count(i => i.IsShort).ToString(), "Short (allocated or backordered more than on hand)");
        ReorderGrid.ItemsSource = _items.Where(i => i.SuggestedQty > 0).ToList();
        Filter();
    }

    private void AddMetric(string value, string label)
    {
        var b = new Border { Style = (Style)FindResource("MetricCard") };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = value, Style = (Style)FindResource("MetricNum") });
        sp.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("MetricLbl") });
        b.Child = sp;
        Metrics.Children.Add(b);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e) => Filter();

    private void Filter()
    {
        if (StockGrid == null || TxGrid == null || BackorderGrid == null) return;
        var q = (SearchBox.Text ?? "").Trim().ToLowerInvariant();
        StockGrid.ItemsSource = _items.Where(i => (q.Length == 0 || $"{i.Number} {i.Name} {i.VendorName}".ToLowerInvariant().Contains(q)) &&
                                                  (ShortOnly.IsChecked != true || i.IsShort || i.SuggestedQty > 0)).ToList();
        var tq = (TxSearch.Text ?? "").Trim().ToLowerInvariant();
        var type = TxTypeBox.SelectedItem as string ?? "All types";
        _txVisible = _tx.Where(t => (type == "All types" || t.Type == type) &&
                                    (TxFrom.SelectedDate is not DateTime f || t.Date >= f) &&
                                    (TxTo.SelectedDate is not DateTime to || t.Date <= to) &&
                                    (tq.Length == 0 || $"{t.Part} {t.Reference} {t.Notes} {t.Location}".ToLowerInvariant().Contains(tq))).ToList();
        TxGrid.ItemsSource = _txVisible;
        BackorderGrid.ItemsSource = _backorders.Where(b => ShowClosedBackorders.IsChecked == true || b.Status == "Open").ToList();
    }

    private void FillBackorder_Click(object sender, RoutedEventArgs e)
    {
        if (BackorderGrid.SelectedItem is not BackorderRow b || b.Status != "Open")
        {
            MessageBox.Show("Pick an open backorder first.", "Backorders", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var filled = InventoryTransactionService.FillFromStock(b.Id);
        MessageBox.Show(filled > 0 ? $"Issued {filled:0.###} from stock against this backorder." : "There is none of this part on hand right now.",
            "Backorders", MessageBoxButton.OK, MessageBoxImage.Information);
        Load();
    }

    private void CancelBackorder_Click(object sender, RoutedEventArgs e)
    {
        if (BackorderGrid.SelectedItem is not BackorderRow b || b.Status != "Open") return;
        if (MessageBox.Show($"Cancel the backorder for {b.Qty:0.###} x {b.Part}? Nothing more will be issued for it.", "Cancel backorder",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        InventoryTransactionService.CancelBackorder(b.Id);
        Load();
    }

    private void NewTx_Click(object sender, RoutedEventArgs e)
    {
        var sel = StockGrid.SelectedItem as StockItem;
        if (new InventoryTransactionWindow(sel is { IsHouse: false } ? sel.Id : null, sel is { IsHouse: true } ? sel.Id : null)
                { Owner = Window.GetWindow(this) }.ShowDialog() == true) Load();
    }

    private void StockGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (StockGrid.SelectedItem is not StockItem s) return;
        if (s.IsHouse) new HousePartEditWindow(s.Id) { Owner = Window.GetWindow(this) }.ShowRecord();
        else new PartEditWindow(s.Id) { Owner = Window.GetWindow(this) }.ShowRecord();
        Load();
    }

    private void Order_Click(object sender, RoutedEventArgs e)
    {
        var sug = _items.Where(i => i.SuggestedQty > 0).Select(i => (i, i.SuggestedQty)).ToList();
        MessageBox.Show(PurchaseOrderService.CreateFromShortages(sug), "Reorder", MessageBoxButton.OK, MessageBoxImage.Information);
        Load();
    }

    private void StockCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "stock.csv" };
        if (dlg.ShowDialog() != true) return;
        var rows = new List<IEnumerable<string>> { new[] { "Part", "Description", "On hand", "Allocated", "Available", "On order", "Reorder point", "Avg cost", "Value" } };
        rows.AddRange(_items.Select(i => new[] { i.Number, i.Name, i.OnHand.ToString("0.###"), i.Allocated.ToString("0.###"), i.Available.ToString("0.###"),
            i.OnOrder.ToString("0.###"), i.ReorderPoint.ToString("0.###"), i.AvgCost.ToString("0.00"), i.Value.ToString("0.00") }));
        Services.SafeFile.WriteText(dlg.FileName, CsvWriter.Build(rows));
        MessageBox.Show("Saved. It opens in Excel.", "Export CSV", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Csv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "inventory-transactions.csv" };
        if (dlg.ShowDialog() != true) return;
        var rows = new List<IEnumerable<string>> { new[] { "Date", "Type", "Part", "Qty", "Location", "Unit cost", "Reference", "Note", "User" } };
        rows.AddRange(_txVisible.Select(t => new[] { t.Date.ToString("yyyy-MM-dd"), t.Type, t.Part, t.Qty.ToString("0.###"), t.Location,
            t.UnitCost.ToString("0.00"), t.Reference, t.Notes, t.User }));
        Services.SafeFile.WriteText(dlg.FileName, CsvWriter.Build(rows));
        MessageBox.Show("Saved. It opens in Excel.", "Export CSV", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
