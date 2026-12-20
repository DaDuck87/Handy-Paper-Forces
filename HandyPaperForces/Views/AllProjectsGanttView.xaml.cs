using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using HandyPaperForces.Services;
using System.Windows.Media;
using System.Windows.Controls;
using HandyPaperForces.Data;
using HandyPaperForces.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.Views;

/// <summary>Every project's tasks on one Gantt chart (old app's All-Projects Gantt).</summary>
public partial class AllProjectsGanttView : UserControl
{
    public AllProjectsGanttView()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh(this, new RoutedEventArgs());
    }

    private void Refresh(object sender, RoutedEventArgs e)
    {
        if (Gantt == null || HideDoneBox == null || LayoutBox == null || ProjectToggles == null) return;
        using var db = new AppDbContext();
        var projects = db.Projects.Include(p => p.Tasks).Include(p => p.Client).ToList()
            .Where(p => p.Tasks.Count > 0 && (HideDoneBox.IsChecked != true || (p.Status != "Completed" && p.Status != "Cancelled")))
            .OrderBy(p => p.Tasks.Min(t => t.StartDate)).ToList();

        // Project on/off switches, each in its project color.
        ProjectToggles.Children.Clear();
        for (int i = 0; i < projects.Count; i++)
        {
            var p = projects[i];
            var color = Palette[i % Palette.Length];
            _colors[p.Id] = color;
            var cb = new CheckBox { IsChecked = !_hidden.Contains(p.Id), Margin = new Thickness(0, 0, 14, 4), VerticalAlignment = VerticalAlignment.Center };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 5, 0),
                Background = (Brush)new BrushConverter().ConvertFromString(color)! });
            sp.Children.Add(new TextBlock { Text = $"PRJ:{p.Number} {p.Name}" });
            cb.Content = sp;
            var pid = p.Id;
            cb.Checked += (_, _) => { _hidden.Remove(pid); Refresh(this, new RoutedEventArgs()); };
            cb.Unchecked += (_, _) => { _hidden.Add(pid); Refresh(this, new RoutedEventArgs()); };
            ProjectToggles.Children.Add(cb);
        }
        projects = projects.Where(p => !_hidden.Contains(p.Id)).ToList();

        if (LayoutBox.SelectedIndex == 1)
        {
            Gantt.RenderRows(SameTaskRows(projects), "No scheduled tasks in the projects shown.");
            return;
        }

        var rows = new List<GanttRow>();
        foreach (var p in projects)
        {
            var vms = new Dictionary<int, ProjectTaskViewModel>();
            foreach (var t in p.Tasks)
                vms[t.Id] = new ProjectTaskViewModel
                {
                    Id = t.Id, Name = t.Name, StartDate = t.StartDate, DurationDays = t.DurationDays, DurationHours = t.DurationHours, SortOrder = t.SortOrder, IsPhase = t.IsPhase,
                    IsMilestone = t.IsMilestone, PercentComplete = t.PercentComplete, Status = t.Status, Owner = t.Owner,
                    BaselineStart = t.BaselineStart, BaselineEnd = t.BaselineEnd, CriticalOverride = t.CriticalOverride, Color = t.Color,
                };
            foreach (var t in p.Tasks)
            {
                vms[t.Id].SetDeps(t.Dependencies().Where(d => vms.ContainsKey(d.TaskId)).Select(d => new DepLink(vms[d.TaskId], d.Type, d.LagDays)));
                if (t.ParentTaskId is int ph && vms.TryGetValue(ph, out var pv) && pv.IsPhase) vms[t.Id].Phase = pv;
            }
            var list = vms.Values.ToList();
            var start = list.Min(t => t.StartDate);
            var end = list.Max(t => t.EndDate);
            rows.Add(new GanttRow
            {
                Kind = "header", Start = start, End = end,
                Label = $"PRJ:{p.Number} {p.Name}" + (p.Client != null ? $"  ·  {p.Client.Name}" : "") + $"  ·  {p.Status}  ·  {start:MM/dd} - {end:MM/dd/yyyy}"
                        + (p.EndDate is DateTime target && end > target ? $"  ·  {(end - target).Days}d past target" : ""),
            });
            var taskRows = GanttBuilder.FromTasks(list);
            if (PhasesOnlyBox.IsChecked == true) taskRows = taskRows.Where(r => r.Kind != "task").ToList();
            foreach (var r in taskRows) r.Indent++;
            rows.AddRange(taskRows);
        }
        Gantt.RenderRows(rows, "No scheduled tasks yet. Add tasks to a project under Projects.");
    }

    private static readonly string[] Palette =
        { "#0038A8", "#FF5910", "#2E9E5B", "#8E44AD", "#D64545", "#1ABC9C", "#B7950B", "#5D6D7E", "#E67E22", "#2C3E50" };
    private readonly Dictionary<int, string> _colors = new();
    private readonly HashSet<int> _hidden = new();

    /// <summary>Old all-projects Gantt: a task with the same name in several projects shares one row,
    /// with one bar per project in that project's color.</summary>
    private List<GanttRow> SameTaskRows(List<Models.Project> projects)
    {
        var rows = new List<GanttRow>();
        var groups = projects.SelectMany(p => p.Tasks.Where(t => !t.IsPhase).Select(t => (p, t)))
            .Where(x => PhasesOnlyBox.IsChecked != true || x.t.IsMilestone)
            .GroupBy(x => x.t.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Min(x => x.t.StartMoment));
        foreach (var g in groups)
        {
            var row = new GanttRow { Label = g.First().t.Name, Kind = "task" };
            foreach (var (p, t) in g.OrderBy(x => x.t.StartMoment))
            {
                var end = t.IsHourly ? t.EndMoment.Date : Models.ShopCalendar.EndDate(t.StartDate, t.DurationDays);
                row.Segments.Add(new GanttSegment(t.StartDate.Date, end, _colors.TryGetValue(p.Id, out var c) ? c : "#0038A8",
                    $"PRJ:{p.Number} {p.Name}\n{t.Name}\n{t.StartDate:MM/dd/yyyy} - {end:MM/dd/yyyy} · {t.PercentComplete}% · {t.Status}"));
            }
            row.Start = row.Segments.Min(x => x.Start);
            row.End = row.Segments.Max(x => x.End);
            row.Tip = string.Join("\n", row.Segments.Select(x => x.Tip.Split('\n')[0]));
            rows.Add(row);
        }
        return rows;
    }

    private void Pdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = Gantt.ExportPdf("All projects schedule", $"As of {DateTime.Today:MM/dd/yyyy}");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Couldn't make the PDF: " + ex.Message, "Gantt PDF", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Print_Click(object sender, RoutedEventArgs e) => Gantt.Print("All projects schedule");
}
