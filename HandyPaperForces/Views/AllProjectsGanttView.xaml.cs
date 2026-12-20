using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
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
        if (Gantt == null || HideDoneBox == null) return;
        using var db = new AppDbContext();
        var projects = db.Projects.Include(p => p.Tasks).Include(p => p.Client).ToList()
            .Where(p => p.Tasks.Count > 0 && (HideDoneBox.IsChecked != true || (p.Status != "Completed" && p.Status != "Cancelled")))
            .OrderBy(p => p.Tasks.Min(t => t.StartDate)).ToList();

        var rows = new List<GanttRow>();
        foreach (var p in projects)
        {
            var vms = new Dictionary<int, ProjectTaskViewModel>();
            foreach (var t in p.Tasks)
                vms[t.Id] = new ProjectTaskViewModel
                {
                    Id = t.Id, Name = t.Name, StartDate = t.StartDate, DurationDays = t.DurationDays, IsPhase = t.IsPhase,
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
                Label = $"#{p.Number} {p.Name}" + (p.Client != null ? $"  ·  {p.Client.Name}" : "") + $"  ·  {p.Status}  ·  {start:MM/dd} - {end:MM/dd/yyyy}"
                        + (p.EndDate is DateTime target && end > target ? $"  ·  {(end - target).Days}d past target" : ""),
            });
            var taskRows = GanttBuilder.FromTasks(list);
            if (PhasesOnlyBox.IsChecked == true) taskRows = taskRows.Where(r => r.Kind != "task").ToList();
            foreach (var r in taskRows) r.Indent++;
            rows.AddRange(taskRows);
        }
        Gantt.RenderRows(rows, "No scheduled tasks yet. Add tasks to a project under Projects.");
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
