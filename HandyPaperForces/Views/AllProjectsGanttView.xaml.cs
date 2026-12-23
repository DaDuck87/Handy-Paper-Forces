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
        Gantt.SegmentClicked += tag => { if (tag is int pid) OpenProject(pid); };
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

        if (LayoutBox.SelectedIndex == 0)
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
                    LockedDate = t.LockedDate, ActualFinish = t.ActualFinish,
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
                    en.LockedDate = t.LockedDate;
                    en.PercentComplete = t.PercentComplete;
                    var deps = t.Deps.Select(d => new TaskDependency(d.Task.Id, d.Type, d.Lag)).ToList();
                    en.DependsOnTaskId = deps.Count > 0 ? deps[0].TaskId : null;
                    en.DependencySpec = ProjectTask.BuildSpec(deps);
                }
                // The project counts as edited, so a project window open on old data can't overwrite this.
                db.Entry(project).State = EntityState.Modified;
                saved++;
            }
            if (saved > 0)
            {
                db.SaveChanges();
                ShopScheduler.RunAll();   // the rest of the shop moves around the change
            }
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
        OpenProject(projectId);
    }

    private void OpenProject(int projectId)
    {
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
    /// <summary>Old app's all-projects chart: one row per phase and per task name, every project stacked on
    /// it in its own color. Each phase row is followed by the tasks in it. Names that differ only in spaces
    /// or capitals share a row ("Cut Clamp bar" / "Cut Clampbar").</summary>
    private List<GanttRow> SameTaskRows(List<Models.Project> projects)
    {
        static string Key(string n) => new string(n.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        var rows = new List<GanttRow>();
        var where = new Dictionary<int, (int Row, string Group)>();   // task id -> its row and group
        var items = projects.SelectMany(p => p.Tasks.Select(t => (p, t))).ToList();
        var byId = items.ToDictionary(x => x.t.Id, x => x.t);
        string PhaseKey(Models.ProjectTask t) => t.ParentTaskId is int ph && byId.TryGetValue(ph, out var pt) && pt.IsPhase ? Key(pt.Name) : "";

        // Rows go in the order the work happens inside each project (a phase that comes first in its
        // projects comes first here), not just by date, so one project's early work doesn't land below another's.
        var rank = new Dictionary<int, double>();
        foreach (var grp in items.GroupBy(x => x.p.Id))
        {
            var ph = grp.Where(x => x.t.IsPhase).OrderBy(x => x.t.StartDate).ThenBy(x => x.t.SortOrder).ToList();
            for (int k = 0; k < ph.Count; k++) rank[ph[k].t.Id] = k;
            foreach (var g2 in grp.Where(x => !x.t.IsPhase).GroupBy(x => x.t.ParentTaskId))
            {
                var ts = g2.OrderBy(x => x.t.StartMoment).ToList();
                for (int k = 0; k < ts.Count; k++) rank[ts[k].t.Id] = k;
            }
        }
        var phases = items.Where(x => x.t.IsPhase).GroupBy(x => Key(x.t.Name))
            .OrderBy(g => g.Average(x => rank[x.t.Id])).ThenBy(g => g.Min(x => x.t.StartDate)).ToList();
        var phaseKeys = phases.Select(g => g.Key).ToList();
        if (items.Any(x => !x.t.IsPhase && PhaseKey(x.t) == "")) phaseKeys.Add("");
        foreach (var pk in phaseKeys)
        {
            var ph = phases.FirstOrDefault(g => g.Key == pk);
            if (ph != null)
            {
                var prow = new GanttRow { Label = ph.First().t.Name.Trim(), Kind = "phase" };
                foreach (var (p, t) in ph)
                {
                    var kids = items.Where(x => x.t.ParentTaskId == t.Id && !x.t.IsPhase).Select(x => x.t).ToList();
                    DateTime s0 = kids.Count > 0 ? kids.Min(k => k.StartMoment) : t.StartMoment, e0 = kids.Count > 0 ? kids.Max(k => k.EndMoment) : t.EndMoment;
                    prow.Segments.Add(new GanttSegment(s0, e0, Color(p.Id), $"PRJ:{p.Number} {p.Name}\n{t.Name.Trim()}\n{s0:MM/dd/yyyy} - {e0:MM/dd/yyyy}", $"p{t.Id}", true, p.Id));
                    where[t.Id] = (rows.Count, $"p{t.Id}");
                }
                Finish(prow);
                rows.Add(prow);
            }
            if (PhasesOnlyBox.IsChecked == true) continue;
            var groups = items.Where(x => !x.t.IsPhase && PhaseKey(x.t) == pk).GroupBy(x => Key(x.t.Name))
                .OrderBy(g => g.Average(x => rank[x.t.Id])).ThenBy(g => g.Min(x => x.t.StartMoment));
            foreach (var g in groups)
            {
                var row = new GanttRow { Label = g.First().t.Name.Trim(), Kind = "task", Indent = 1 };
                foreach (var (p, t) in g.OrderBy(x => x.t.StartMoment))
                {
                    var probe = new GanttRow { Start = t.StartDate.Date, End = t.IsHourly ? t.EndMoment.Date : t.EndDate };
                    if (!string.IsNullOrEmpty(t.Parts))
                        foreach (var (ps, h) in Models.ProjectTask.ParseParts(t.Parts))
                            probe.Segments.Add(new GanttSegment(Models.ShopCalendar.NextWorkMoment(ps), Models.ShopCalendar.AddWorkHours(Models.ShopCalendar.NextWorkMoment(ps), h), "", ""));
                    else if (t.IsHourly) { probe.StartAt = t.StartMoment; probe.EndAt = t.EndMoment; }
                    var pieces = probe.WorkPieces();
                    if (pieces.Count == 0) pieces.Add((t.StartMoment, t.EndMoment));
                    var tip = $"PRJ:{p.Number} {p.Name}\n{t.Name.Trim()}\n{t.StartMoment:MM/dd/yyyy h:mm tt} - {t.EndMoment:MM/dd/yyyy h:mm tt} · {t.PercentComplete}% · {t.Status}\nClick to open the project";
                    foreach (var (ps, pe) in pieces) row.Segments.Add(new GanttSegment(ps, pe, Color(p.Id), tip, $"t{t.Id}", false, p.Id));
                    where[t.Id] = (rows.Count, $"t{t.Id}");
                }
                Finish(row);
                rows.Add(row);
            }
        }
        // Each project's own links, drawn between its bars.
        foreach (var (p, t) in items)
        {
            if (!where.TryGetValue(t.Id, out var me)) continue;
            foreach (var d in t.Dependencies())
                if (where.TryGetValue(d.TaskId, out var from))
                    rows[me.Row].SegPreds.Add((from.Row, from.Group, me.Group, d.Type));
        }
        return rows;

        string Color(int pid) => _colors.TryGetValue(pid, out var c) ? c : "#0038A8";
        static void Finish(GanttRow r)
        {
            r.Start = r.Segments.Min(x => x.Start).Date;
            r.End = r.Segments.Max(x => x.End).Date;
            r.Tip = string.Join("\n", r.Segments.Select(x => x.Tip.Split('\n')[0]).Distinct());
        }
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
