using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.Views;

/// <summary>Shared bits for the lists shown under a section's tiles.</summary>
public abstract class SectionList : StackPanel
{
    protected readonly DataGrid List = new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, SelectionMode = DataGridSelectionMode.Single,
        Margin = new Thickness(0, 0, 0, 18), VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };
    protected readonly TextBlock Heading = new() { FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 6) };

    protected SectionList()
    {
        Margin = new Thickness(0, 8, 0, 0);
        Children.Add(Heading);
        Children.Add(List);
        Loaded += (_, _) => { try { Refresh(); } catch (Exception ex) { Heading.Text += " (couldn't load: " + ex.Message + ")"; } };
    }

    protected abstract void Refresh();

    protected void Col(string header, string path, double stars, string? format = null)
        => List.Columns.Add(new DataGridTextColumn
        {
            Header = header, Width = new DataGridLength(stars, DataGridLengthUnitType.Star),
            Binding = new Binding(path) { StringFormat = format, Mode = BindingMode.OneWay },
        });

    protected static object? Row(MouseButtonEventArgs e)
    {
        for (var d = e.OriginalSource as DependencyObject; d != null; d = d is Visual ? VisualTreeHelper.GetParent(d) : null)
        {
            if (d is System.Windows.Controls.Primitives.DataGridColumnHeader) return null;
            if (d is DataGridRow row) return row.Item;
        }
        return null;
    }
}

/// <summary>Sales &amp; Clients landing page, under the tiles: estimates not yet converted. Double-click to open.</summary>
public class OpenEstimatesList : SectionList
{
    private sealed record EstRow(int Id, string Number, string Customer, DateTime Date, string Status, decimal Total);

    public OpenEstimatesList()
    {
        Col("Number", "Number", 0.7); Col("Customer", "Customer", 2); Col("Date", "Date", 0.8, "MM/dd/yyyy");
        Col("Status", "Status", 0.8); Col("Total", "Total", 0.8, "C");
        List.Cursor = Cursors.Hand; List.ToolTip = "Double-click to open";
        List.MouseDoubleClick += (_, e) =>
        {
            if (Row(e) is not EstRow r) return;
            new DocumentEditWindow(DocType.Estimate, r.Id) { Owner = Window.GetWindow(this) }.ShowDialog();
            Refresh();
        };
    }

    protected override void Refresh()
    {
        using var db = new AppDbContext();
        var rows = db.Documents.AsNoTracking().Include(d => d.Items)
            .Where(d => d.Type == DocType.Estimate && d.Status != "Converted").ToList()
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.Number)
            .Select(d => new EstRow(d.Id, d.NumberLabel, d.CustomerName, d.Date, d.Status, d.Total)).ToList();
        List.ItemsSource = rows;
        Heading.Text = $"Open estimates ({rows.Count})";
    }
}

/// <summary>Purchasing &amp; Inventory landing page, under the tiles: parts that are short for jobs or at/below
/// their reorder point (counting what's reserved and on order).</summary>
public class LowStockList : SectionList
{
    private sealed record StockRow(string Part, string Unit, decimal OnHand, decimal Reserved, decimal Available, decimal OnOrder, decimal ReorderPoint, decimal Order);

    public LowStockList()
    {
        Col("Part", "Part", 2.2); Col("Unit", "Unit", 0.5); Col("On hand", "OnHand", 0.7, "0.###"); Col("Reserved", "Reserved", 0.7, "0.###");
        Col("Available", "Available", 0.7, "0.###"); Col("On order", "OnOrder", 0.7, "0.###"); Col("Reorder point", "ReorderPoint", 0.8, "0.###");
        Col("Suggested order", "Order", 0.9, "0.###");
    }

    protected override void Refresh()
    {
        using var db = new AppDbContext();
        var rows = new StockCalculator(db).Items.Values
            .Where(i => i.Active && (i.SuggestedQty > 0 || i.IsShort))
            .OrderBy(i => i.Available - i.ReorderPoint).ThenBy(i => i.Label)
            .Select(i => new StockRow(i.Label, i.Unit, i.OnHand, i.Allocated, i.Available, i.OnOrder, i.ReorderPoint, i.SuggestedQty)).ToList();
        List.ItemsSource = rows;
        Heading.Text = $"Low inventory ({rows.Count})";
    }
}
