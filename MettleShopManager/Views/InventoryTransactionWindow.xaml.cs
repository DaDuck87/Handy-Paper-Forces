using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;

namespace MettleShopManager.Views;

/// <summary>Old app's TxForm: Receipt, Issue, Return, Adjustment (needs a reason) or Transfer between locations.</summary>
public partial class InventoryTransactionWindow : Window
{
    private readonly StockCalculator _stock;

    public InventoryTransactionWindow(int? partId = null, int? housePartId = null, string type = "Receipt")
    {
        InitializeComponent();
        using var db = new AppDbContext();
        _stock = new StockCalculator(db);
        ItemBox.ItemsSource = _stock.Items.Values.Where(i => i.Active || i.Id == partId || i.Id == housePartId)
            .OrderBy(i => i.IsHouse).ThenBy(i => i.Number).ToList();
        ItemBox.SelectedItem = _stock.Get(partId, housePartId) ?? ((System.Collections.Generic.List<StockItem>)ItemBox.ItemsSource).FirstOrDefault();
        if (partId != null || housePartId != null) ItemBox.IsEnabled = false;

        TypeBox.ItemsSource = InventoryTransaction.Types;
        TypeBox.SelectedItem = InventoryTransaction.Types.Contains(type) ? type : "Receipt";

        var locs = _stock.Items.Values.SelectMany(i => i.Locations.Keys).Append("MAIN").Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList();
        LocBox.ItemsSource = locs;
        ToBox.ItemsSource = locs;
        LocBox.Text = "MAIN";

        RefBox.ItemsSource = db.Projects.OrderBy(p => p.Name).Select(p => "Project: " + p.Name).ToList()
            .Concat(db.WorkOrders.OrderByDescending(w => w.Number).Select(w => "WO #" + w.Number).ToList()).ToList();
        Update();
    }

    private StockItem? Item => ItemBox.SelectedItem as StockItem;
    private string Type => TypeBox.SelectedItem as string ?? "Receipt";

    private void Item_Changed(object sender, SelectionChangedEventArgs e) => Update();
    private void Type_Changed(object sender, SelectionChangedEventArgs e) => Update();

    private void Update()
    {
        if (QtyLabel == null) return;
        var t = Type;
        QtyLabel.Content = t == "Adjustment" ? "Quantity (+ or −)" : "Quantity";
        ToPanel.Visibility = t == "Transfer" ? Visibility.Visible : Visibility.Collapsed;
        LocLabel.Content = t == "Transfer" ? "From location" : "Location / bin";
        CostPanel.Visibility = t == "Receipt" ? Visibility.Visible : Visibility.Collapsed;
        ReasonLabel.Content = t == "Adjustment" ? "Reason (required)" : "Note";
        var i = Item;
        OnHandText.Text = i == null ? "" : $"On hand: {i.LocationsText}  ·  available {i.Available:0.###}  ·  on order {i.OnOrder:0.###}";
        if (i != null && string.IsNullOrWhiteSpace(CostBox.Text) && i.StdCost > 0) CostBox.Text = i.StdCost.ToString("0.00");
    }

    private void Post_Click(object sender, RoutedEventArgs e)
    {
        var i = Item;
        if (i == null || !decimal.TryParse(QtyBox.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var q) || q == 0)
        {
            MessageBox.Show("Choose a part and enter a quantity.", "Inventory", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var t = Type;
        if (t != "Adjustment" && q < 0) { MessageBox.Show("Enter a positive quantity.", "Inventory"); return; }
        if (t == "Adjustment" && string.IsNullOrWhiteSpace(ReasonBox.Text)) { MessageBox.Show("An adjustment needs a reason.", "Inventory"); return; }
        var loc = string.IsNullOrWhiteSpace(LocBox.Text) ? "MAIN" : LocBox.Text.Trim().ToUpperInvariant();
        var here = i.Locations.TryGetValue(loc, out var h) ? h : 0;
        int? pid = i.IsHouse ? null : i.Id, hid = i.IsHouse ? i.Id : null;
        var reference = (RefBox.Text ?? "").Trim();
        var note = ReasonBox.Text.Trim();
        if (t == "Issue" && q > here)
        {
            // Use / ship what's on hand now; the rest waits on a backorder that the next receipt fills.
            var back = q - Math.Max(0, here);
            var ask = here > 0
                ? $"Only {here:0.###} on hand at {loc}.\n\nIssue {here:0.###} now and put the other {back:0.###} on backorder?"
                : $"Nothing on hand at {loc}.\n\nPut all {q:0.###} on backorder? It is filled automatically when stock is received.";
            if (MessageBox.Show(ask, "Not enough in stock", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            InventoryTransactionService.IssueOrBackorder(pid, hid, q, loc, reference, note);
            DialogResult = true;
            return;
        }
        if ((t == "Transfer" || (t == "Adjustment" && q < 0)) && Math.Abs(q) > here)
        {
            MessageBox.Show($"Only {here:0.###} on hand at {loc}.", "Inventory", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (t == "Transfer")
        {
            var to = (ToBox.Text ?? "").Trim().ToUpperInvariant();
            if (to.Length == 0) { MessageBox.Show("Enter the destination location.", "Inventory"); return; }
            if (to == loc) { MessageBox.Show("The destination is the same as the source.", "Inventory"); return; }
            InventoryTransactionService.Transfer(pid, hid, q, loc, to, reference, note);
        }
        else
        {
            decimal.TryParse(CostBox.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var cost);
            var filled = InventoryTransactionService.Post(pid, hid, t, t == "Issue" ? -q : q, reference, note, loc, t == "Receipt" ? cost : 0);
            if (filled != null)
                MessageBox.Show("Backorders filled from this receipt:\n\n" + filled, "Backorders", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
