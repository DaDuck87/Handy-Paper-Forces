using System;
using MettleShopManager.Services;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using MettleShopManager.Data;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Views;

/// <summary>Projects &amp; Work landing page, under the tiles: every current project and every work
/// order still in the shop (not completed or cancelled). Double-click one to open it.</summary>
public class InHouseList : StackPanel
{
    private sealed record ProjectRow(int Id, string Number, string Name, string Client, string Status, DateTime Start, DateTime? Target,
        string Finish, string Progress, string Next);
    private sealed record WorkOrderRow(int Id, string Number, string Job, string Client, string Project, string Status, string Priority,
        DateTime Date, DateTime? Scheduled);

    private readonly DataGrid _projects = Grid();
    private readonly DataGrid _workOrders = Grid();
    private readonly TextBlock _projectsTitle = Title();
    private readonly TextBlock _workOrdersTitle = Title();

    public InHouseList()
    {
        Margin = new Thickness(0, 8, 0, 0);
        Children.Add(_projectsTitle);
        Col(_projects, "Number", "Number", 0.8); Col(_projects, "Project", "Name", 2); Col(_projects, "Client", "Client", 1.3);
        Col(_projects, "Status", "Status", 0.8); Col(_projects, "Start", "Start", 0.8, "MM/dd/yyyy"); Col(_projects, "Target", "Target", 0.8, "MM/dd/yyyy");
        Col(_projects, "Planned finish", "Finish", 0.9); Col(_projects, "Done", "Progress", 0.5); Col(_projects, "Next up", "Next", 1.8);
        _projects.MouseDoubleClick += (_, e) => { if (Row(e) is ProjectRow r) Open(new ProjectEditWindow(r.Id)); };
        Children.Add(_projects);

        Children.Add(_workOrdersTitle);
        Col(_workOrders, "Number", "Number", 0.8); Col(_workOrders, "Job", "Job", 2); Col(_workOrders, "Client", "Client", 1.3);
        Col(_workOrders, "Project", "Project", 1.3); Col(_workOrders, "Status", "Status", 0.8); Col(_workOrders, "Priority", "Priority", 0.7);
        Col(_workOrders, "Date", "Date", 0.8, "MM/dd/yyyy"); Col(_workOrders, "Scheduled", "Scheduled", 0.8, "MM/dd/yyyy");
        _workOrders.MouseDoubleClick += (_, e) => { if (Row(e) is WorkOrderRow r) Open(new WorkOrderEditWindow(r.Id, null)); };
        Children.Add(_workOrders);
        Loaded += (_, _) => Refresh();
    }

    private void Refresh()
    {
        try
        {
            using var db = new AppDbContext();
            var projects = db.Projects.AsNoTracking().Include(p => p.Client).Include(p => p.Tasks)
                .Where(p => p.Status != "Completed" && p.Status != "Cancelled").ToList()
                .OrderBy(p => p.StartDate).ThenBy(p => p.Number).ToList();
            _projects.ItemsSource = projects.Select(p =>
            {
                var work = p.Tasks.Where(t => !t.IsPhase).ToList();
                var total = work.Sum(t => Math.Max(1, t.DurationDays));
                var pct = total > 0 ? (int)Math.Round(work.Sum(t => (double)t.PercentComplete * Math.Max(1, t.DurationDays)) / total) : 0;
                var finish = work.Count > 0 ? work.Max(t => t.IsHourly ? t.EndMoment.Date : t.EndDate) : (DateTime?)null;
                var next = work.Where(t => t.PercentComplete < 100 && t.Status != "Done").OrderBy(t => t.StartMoment).FirstOrDefault();
                return new ProjectRow(p.Id, p.NumberLabel, p.Name, p.Client?.Name ?? "", p.Status, p.StartDate, p.EndDate,
                    finish?.ToString("MM/dd/yyyy") ?? "no tasks", work.Count > 0 ? pct + "%" : "",
                    next == null ? "" : $"{next.Name} ({next.StartMoment:MM/dd})");
            }).ToList();
            _projectsTitle.Text = $"Current projects ({projects.Count})";

            var wos = db.WorkOrders.AsNoTracking().Include(w => w.Client).Include(w => w.Project)
                .Where(w => w.Status != "Completed" && w.Status != "Cancelled").ToList()
                .OrderBy(w => w.ScheduledDate ?? w.Date).ThenBy(w => w.Number).ToList();
            _workOrders.ItemsSource = wos.Select(w => new WorkOrderRow(w.Id, w.NumberLabel,
                string.IsNullOrWhiteSpace(w.Job) ? w.Description : w.Job, w.Client?.Name ?? "",
                w.Project == null ? "" : $"{w.Project.NumberLabel} {w.Project.Name}", w.Status, w.Priority, w.Date, w.ScheduledDate)).ToList();
            _workOrdersTitle.Text = $"Work orders in house ({wos.Count})";
        }
        catch (Exception ex)
        {
            _projectsTitle.Text = "Current projects (couldn't load: " + ex.Message + ")";
        }
    }

    private void Open(Window w)
    {
        w.Owner = Window.GetWindow(this);
        w.ShowRecord();
        Refresh();
    }

    private static object? Row(MouseButtonEventArgs e)
    {
        for (var d = e.OriginalSource as DependencyObject; d != null; d = d is Visual ? VisualTreeHelper.GetParent(d) : null)
        {
            if (d is System.Windows.Controls.Primitives.DataGridColumnHeader) return null;
            if (d is DataGridRow row) return row.Item;
        }
        return null;
    }

    private static DataGrid Grid() => new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal, SelectionMode = DataGridSelectionMode.Single,
        Margin = new Thickness(0, 0, 0, 18), Cursor = Cursors.Hand, ToolTip = "Double-click to open",
    };

    private static TextBlock Title() => new() { FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 6) };

    private static void Col(DataGrid g, string header, string path, double stars, string? format = null)
        => g.Columns.Add(new DataGridTextColumn
        {
            Header = header, Width = new DataGridLength(stars, DataGridLengthUnitType.Star),
            Binding = new Binding(path) { StringFormat = format, Mode = BindingMode.OneWay },
        });
}
