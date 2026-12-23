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
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.Views;

/// <summary>Every project's tasks on one Gantt chart (old app's All-Projects Gantt).</summary>
public partial class AllProjectsGanttView : UserControl
{
    public AllProjectsGanttView()
    {
        InitializeComponent();
        Gantt.AllowEditing = true;
        Gantt.FitToView = true;   // one chart: the whole schedule fits the width and every row shows (no scroll bars)
        Gantt.AllowRowReorder = false;   // rows stay inside their project; order them in the project window
        Gantt.TasksEdited += SaveEdits;
        Gantt.RowDoubleClicked += OpenRow;
        Loaded += (_, _) => Refresh(this, new RoutedEventArgs());
    }

    /// <summary>What was on the chart for one project: its tasks as loaded, so edits can be saved.</summary>
    private sealed class Shown
    {
        public int ProjectId;
        public int ProjectVersion;
        public List<ProjectTaskViewModel> Tasks = new();
        public Dictionary<ProjectTaskViewModel, string> Before = new();
    }
    private readonly List<Shown> _shown = new();
    private readonly Dictionary<GanttRow, int> _rowProject = new();

    private static string Snapshot(ProjectTaskViewModel t)
        => $"{t.StartDate:O}|{t.Parts}|{t.DurationDays}|{t.DurationHours}|{t.PercentComplete}|" + string.Join(",", t.Deps.Select(d => $"{d.Task.Id}:{d.Type}:{d.Lag}"));

    private void Refresh(object sender, RoutedEventArgs e)
    {
        if (Gantt == null || HideDoneBox == null || LayoutBox == null || ProjectToggles == null) return;
        using var db = new AppDbContext();
        var projects = db.Projects.Include(p => p.Tasks).Include(p => p.Client).ToList()
            .Where(p => HideDoneBox.IsChecked != true || (p.Status != "Completed" && p.Status != "Cancelled"))
            .OrderBy(p => p.Tasks.Count == 0 ? 1 : 0)
            .ThenBy(p => p.Tasks.Count > 0 ? p.Tasks.Min(t => t.StartDate) : p.StartDate)
            .ThenBy(p => p.Number).ToList();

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
            sp.Children.Add(new TextBlock { Text = $"PRJ:{p.Number} {p.Name}" + (p.Tasks.Count == 0 ? " (no tasks yet)" : "") });
            cb.Content = sp;
            var pid = p.Id;
            cb.Checked += (_, _) => { _hidden.Remove(pid); Refresh(this, new RoutedEventArgs()); };
            cb.Unchecked += (_, _) => { _hidden.Add(pid); Refresh(this, new RoutedEventArgs()); };
            ProjectToggles.Children.Add(cb);
        }
        projects = projects.Where(p => !_hidden.Contains(p.Id)).ToList();
        _shown.Clear();
        _rowProject.Clear();

        if (LayoutBox.SelectedIndex == 1)
        {
            Gantt.AllowEditing = false;
            Gantt.RenderRows(SameTaskRows(projects.Where(p => p.Tasks.Count > 0).ToList()), "No scheduled tasks in the projects shown.");
            return;
        }
        Gantt.AllowEditing = true;

        var rows = new List<GanttRow>();
        foreach (var p in projects)
        {
            if (p.Tasks.Count == 0)
            {
                var empty = new GanttRow
                {
                    Kind = "header", Start = p.StartDate, End = p.EndDate ?? p.StartDate,
                    Label = $"PRJ:{p.Number} {p.Name}" + (p.Client != null ? $"  ·  {p.Client.Name}" : "") + $"  ·  {p.Status}  ·  no tasks yet (double-click to add them)",
                };
                _rowProject[empty] = p.Id;
                rows.Add(empty);
                continue;
            }
            var vms = new Dictionary<int, ProjectTaskViewModel>();
            foreach (var t in p.Tasks)
                vms[t.Id] = new ProjectTaskViewModel
                {
                    Id = t.Id, Name = t.Name, StartDate = t.StartDate, DurationDays = t.DurationDays, DurationHours = t.DurationHours, SortOrder = t.SortOrder, IsPhase = t.IsPhase,
                    IsMilestone = t.IsMilestone, PercentComplete = t.PercentComplete, Status = t.Status, Owner = t.Owner,
                    BaselineStart = t.BaselineStart, BaselineEnd = t.BaselineEnd, CriticalOverride = t.CriticalOverride, Color = t.Color,
                };
            foreach (var t in p.Tasks.Where(t => !string.IsNullOrEmpty(t.Parts))) vms[t.Id].SetParts(t.Parts);
            foreach (var t in p.Tasks)
            {
                vms[t.Id].SetDeps(t.Dependencies().Where(d => vms.ContainsKey(d.TaskId)).Select(d => new DepLink(vms[d.TaskId], d.Type, d.LagDays)));
                if (t.ParentTaskId is int ph && vms.TryGetValue(ph, out var pv) && pv.IsPhase) vms[t.Id].Phase = pv;
            }
            var list = vms.Values.ToList();
            // Phases are drawn over the tasks in them (older saves could leave a phase's own dates behind).
            ScheduleMath.FitPhases(list);
            var shown = new Shown { ProjectId = p.Id, ProjectVersion = p.Version, Tasks = list };
            foreach (var t in list) shown.Before[t] = Snapshot(t);
            _shown.Add(shown);

            var start = list.Min(t => t.StartDate);
            var end = list.Max(t => t.EndDate);
            var header = new GanttRow
            {
                Kind = "header", Start = start, End = end,
                Label = $"PRJ:{p.Number} {p.Name}" + (p.Client != null ? $"  ·  {p.Client.Name}" : "") + $"  ·  {p.Status}  ·  {start:MM/dd} - {end:MM/dd/yyyy}"
                        + (p.EndDate is DateTime target && end > target ? $"  ·  {(end - target).Days}d past target" : ""),
            };
            _rowProject[header] = p.Id;
            rows.Add(header);
            var taskRows = GanttBuilder.FromTasks(list);
            if (PhasesOnlyBox.IsChecked == true)
            {
                taskRows = taskRows.Where(r => r.Kind != "task").ToList();
                foreach (var r in taskRows) r.Preds.Clear();   // links point at rows no longer shown
            }
            foreach (var r in taskRows) { r.Indent++; _rowProject[r] = p.Id; }
            rows.AddRange(taskRows);
        }
        // Dependency arrows on the printout point at row numbers inside each project's block; shift them.
        int offset = 0;
        foreach (var r in rows)
        {
            if (r.Kind == "header") { offset = rows.IndexOf(r) + 1; continue; }
            for (int k = 0; k < r.Preds.Count; k++) r.Preds[k] = (r.Preds[k].Row + offset, r.Preds[k].Type);
        }
        Gantt.RenderRows(rows, "No projects to show.");
    }

    /// <summary>A bar was dragged: the same schedule rules as the project window run, then the changed tasks are saved.</summary>
    private void SaveEdits()
    {
        try
        {
            using var db = new AppDbContext();
            int saved = 0;
            foreach (var sh in _shown)
            {
                // Only the project whose bar was dragged is worked out and saved; the others are left alone.
                if (sh.Tasks.All(t => sh.Before.TryGetValue(t, out var was) && was == Snapshot(t))) continue;
                ScheduleMath.Cascade(sh.Tasks);
                ScheduleMath.FitPhases(sh.Tasks);
                var changed = sh.Tasks.Where(t => sh.Before.TryGetValue(t, out var b) && b != Snapshot(t)).ToList();
                if (changed.Count == 0) continue;

                var project = db.Projects.FirstOrDefault(x => x.Id == sh.ProjectId);
                if (project == null) continue;
                if (project.Version != sh.ProjectVersion)
                {
                    MessageBox.Show($"PRJ:{project.Number} {project.Name} was changed by {(string.IsNullOrWhiteSpace(project.ChangedBy) ? "someone else" : project.ChangedBy)} after this chart was opened, so this move wasn't saved. The chart now shows the latest schedule.",
                        "Schedule changed", MessageBoxButton.OK, MessageBoxImage.Information);
                    continue;
                }
                var ids = changed.Select(t => t.Id).ToList();
                var entities = db.ProjectTasks.Where(t => t.ProjectId == sh.ProjectId && ids.Contains(t.Id)).ToList();
                foreach (var t in changed)
                {
                    var en = entities.FirstOrDefault(x => x.Id == t.Id);
                    if (en == null) continue;
                    en.StartDate = t.StartDate;
                    en.DurationDays = t.DurationDays;
                    en.DurationHours = t.DurationHours;
                    en.Parts = t.Parts;
                    en.PercentComplete = t.PercentComplete;
                    var deps = t.Deps.Select(d => new TaskDependency(d.Task.Id, d.Type, d.Lag)).ToList();
                    en.DependsOnTaskId = deps.Count > 0 ? deps[0].TaskId : null;
                    en.DependencySpec = ProjectTask.BuildSpec(deps);
                }
                // The project counts as edited, so a project window open on old data can't overwrite this.
                db.Entry(project).State = EntityState.Modified;
                saved++;
            }
            if (saved > 0) db.SaveChanges();
        }
        catch (Exception ex)
        {
            App.LogError(ex);
            MessageBox.Show("Couldn't save the schedule change: " + ex.Message, "Schedule", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        Refresh(this, new RoutedEventArgs());
    }

    /// <summary>Double-click a project's header or one of its tasks: open the project to change its tasks.</summary>
    private void OpenRow(GanttRow row)
    {
        if (!_rowProject.TryGetValue(row, out var projectId)) return;
        var w = new ProjectEditWindow(projectId) { Owner = Window.GetWindow(this) };
        w.ShowDialog();
        Refresh(this, new RoutedEventArgs());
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
