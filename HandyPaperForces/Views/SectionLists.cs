using System;
using HandyPaperForces.Services;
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
            new DocumentEditWindow(DocType.Estimate, r.Id) { Owner = Window.GetWindow(this) }.ShowRecord();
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

/// <summary>Team landing page, under the tiles: who is clocked in right now. Admin only unless a role is given
/// "Who's clocked in" under Team &gt; Roles.</summary>
public class ClockedInList : SectionList
{
    private sealed record InRow(string Employee, DateTime Since, string Hours, string Job);

    public ClockedInList()
    {
        Col("Employee", "Employee", 1.6); Col("Clocked in", "Since", 1, "ddd MM/dd h:mm tt"); Col("Hours so far", "Hours", 0.7); Col("Job", "Job", 2);
    }

    protected override void Refresh()
    {
        using var db = new AppDbContext();
        var rows = db.TimeClockEntries.AsNoTracking().Include(t => t.Employee).Include(t => t.WorkOrder).Include(t => t.Project)
            .Where(t => t.ClockOut == null && t.ManualHours == null).ToList()
            .OrderBy(t => t.ClockIn)
            .Select(t => new InRow(t.Employee?.Name ?? "", t.ClockIn, (DateTime.Now - t.ClockIn).TotalHours.ToString("0.0"),
                t.WorkOrder != null ? $"{t.WorkOrder.NumberLabel} {t.WorkOrder.Job}".Trim()
                : t.Project != null ? $"{t.Project.NumberLabel} {t.Project.Name}" : "")).ToList();
        List.ItemsSource = rows;
        Heading.Text = $"Clocked in now ({rows.Count})";
    }
}

/// <summary>Team landing page, under the tiles: the company contact list (active employees).</summary>
public class ContactList : SectionList
{
    private sealed record ContactRow(string Name, string Position, string Phone, string Email);

    public ContactList()
    {
        Col("Name", "Name", 1.4); Col("Position", "Position", 1.2); Col("Phone", "Phone", 1); Col("Email", "Email", 1.6);
    }

    protected override void Refresh()
    {
        using var db = new AppDbContext();
        var rows = db.Employees.AsNoTracking().Where(e => e.Active).OrderBy(e => e.Name).ToList()
            .Select(e => new ContactRow(e.Name, e.Position, e.Phone, e.Email)).ToList();
        List.ItemsSource = rows;
        Heading.Text = $"Company contacts ({rows.Count})";
    }
}

/// <summary>Team landing page: the signed-in person's direct supervisor and how to reach them
/// (from the employee linked to their user account).</summary>
public class MySupervisorCard : Border
{
    public MySupervisorCard()
    {
        SetResourceReference(StyleProperty, "CardBorder");
        HorizontalAlignment = HorizontalAlignment.Left;
        Margin = new Thickness(0, 8, 0, 12);
        var body = new StackPanel();
        body.Children.Add(new TextBlock { Text = "Your direct supervisor", FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 6) });
        Employee? sup = null; string note = "";
        try
        {
            var empId = Services.CurrentSession.CurrentUser?.EmployeeId;
            if (empId == null) note = "Your user account isn't linked to an employee (Team > Users).";
            else
            {
                using var db = new AppDbContext();
                var me = db.Employees.AsNoTracking().Include(e => e.Supervisor).FirstOrDefault(e => e.Id == empId);
                sup = me?.Supervisor;
                if (sup == null) note = "No supervisor set (Team > Employees > Direct supervisor).";
            }
        }
        catch (Exception ex) { note = "Couldn't load: " + ex.Message; }
        if (sup != null)
        {
            body.Children.Add(new TextBlock { Text = sup.Name, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrWhiteSpace(sup.Position)) body.Children.Add(new TextBlock { Text = sup.Position });
            if (!string.IsNullOrWhiteSpace(sup.Phone)) body.Children.Add(new TextBlock { Text = "Phone: " + sup.Phone });
            if (!string.IsNullOrWhiteSpace(sup.Email)) body.Children.Add(new TextBlock { Text = "Email: " + sup.Email });
        }
        else body.Children.Add(new TextBlock { Text = note, TextWrapping = TextWrapping.Wrap });
        Child = body;
    }
}

/// <summary>Manufacturing landing page, under the tiles: the last 10 components, assemblies and system types
/// added (from the activity log; time estimates left out). Double-click a component or assembly to open it.</summary>
public class RecentManufacturingList : SectionList
{
    private sealed record AddedRow(DateTime At, string Kind, string Name, string By);

    private static readonly (string Prefix, string Kind, string Page)[] Kinds =
    {
        ("Added component: ", "Component", "components"),
        ("Added assembly: ", "Assembly", "assemblies"),
        ("Added system type: ", "System type", "systemtypes"),
    };

    public RecentManufacturingList()
    {
        Col("Added", "At", 1, "MM/dd/yyyy h:mm tt"); Col("Type", "Kind", 0.8); Col("Name", "Name", 2.2); Col("By", "By", 0.8);
        List.ToolTip = "Double-click a component or assembly to open it";
        List.MouseDoubleClick += (_, e) =>
        {
            if (Row(e) is not AddedRow r) return;
            using var db = new AppDbContext();
            if (r.Kind == "Component" && db.FabricationComponents.FirstOrDefault(c => c.Name == r.Name) is FabricationComponent c)
                new FabricationComponentEditWindow(c) { Owner = Window.GetWindow(this) }.ShowRecord();
            else if (r.Kind == "Assembly" && db.Assemblies.FirstOrDefault(a => a.Name == r.Name) is Assembly a)
                new AssemblyEditWindow(a.Id) { Owner = Window.GetWindow(this) }.ShowRecord();
            else return;
            Refresh();
        };
    }

    protected override void Refresh()
    {
        using var db = new AppDbContext();
        var allowed = Kinds.Where(k => Services.PageAccess.CanOpen(k.Page)).ToList();
        // Only items that still exist (by name) are listed.
        var comps = db.FabricationComponents.Select(c => c.Name).ToHashSet();
        var asms = db.Assemblies.Select(a => a.Name).ToHashSet();
        var systems = db.SystemTypes.Select(s => s.Name).ToHashSet();
        var rows = new System.Collections.Generic.List<AddedRow>();
        foreach (var log in db.ActivityLog.AsNoTracking().Where(l => l.Text.StartsWith("Added ")).OrderByDescending(l => l.At).ThenByDescending(l => l.Id).Take(2000))
        {
            foreach (var k in allowed)
            {
                if (!log.Text.StartsWith(k.Prefix)) continue;
                var name = log.Text[k.Prefix.Length..].Trim();
                var exists = k.Kind switch { "Component" => comps.Contains(name), "Assembly" => asms.Contains(name), _ => systems.Contains(name) };
                if (exists && !rows.Any(r => r.Kind == k.Kind && r.Name == name)) rows.Add(new AddedRow(log.At, k.Kind, name, log.User));
            }
            if (rows.Count >= 10) break;
        }
        List.ItemsSource = rows;
        Heading.Text = "Recently added";
    }
}
