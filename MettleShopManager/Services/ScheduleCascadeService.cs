using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

public static class ScheduleCascadeService
{
    /// <summary>
    /// Works out start dates from the links between tasks. A link sets the EARLIEST a task may start
    /// (after its predecessor finishes, plus any lag): a task that would start before that is pushed
    /// to it, and everything after it follows; a later date the user picked (a gap) is kept.
    /// Phases are then stretched over their tasks.
    /// </summary>
    public static void Recalculate(int projectId)
    {
        using var db = new AppDbContext();
        var tasks = db.ProjectTasks.Where(t => t.ProjectId == projectId).ToList();
        if (tasks.Count == 0) return;

        // Every task starts on working time (weekends, days off and after-hours starts move forward).
        foreach (var t in tasks.Where(t => !t.IsPhase && string.IsNullOrEmpty(t.Parts) && !t.LockedDate))
        {
            var ws = ProjectTask.WorkStart(t.StartDate, t.DurationHours);
            if (ws != t.StartDate) t.StartDate = ws;
            if (t.IsHourly) { var d = ProjectTask.DaysFor(t.StartDate, t.DurationHours); if (d != t.DurationDays) t.DurationDays = d; }
        }
        var byId = tasks.ToDictionary(t => t.Id);
        var resolved = new HashSet<int>();

        // Root tasks are already "resolved" as-is.
        // A finished task no longer holds back the tasks after it.
        var preds = tasks.ToDictionary(t => t.Id, t => t.Dependencies()
            .Where(d => byId.ContainsKey(d.TaskId) && byId[d.TaskId].PercentComplete < 100 && byId[d.TaskId].Status != "Done").ToList());
        foreach (var t in tasks.Where(t => preds[t.Id].Count == 0))
            resolved.Add(t.Id);

        // Repeatedly resolve any task whose predecessor has already been resolved.
        // Bounded by tasks.Count to tolerate an accidental dependency cycle without hanging.
        for (int pass = 0; pass < tasks.Count && resolved.Count < tasks.Count; pass++)
        {
            foreach (var t in tasks)
            {
                if (resolved.Contains(t.Id)) continue;
                // Starts the next working day after the LAST of its predecessors finishes.
                if (preds[t.Id].All(d => resolved.Contains(d.TaskId)))
                {
                    // Links set the earliest start; a later date the user chose (a gap) is kept.
                    var earliest = preds[t.Id].Max(d => ProjectTask.Bound(byId[d.TaskId].StartMoment, byId[d.TaskId].EndMoment, d.Type, d.LagDays, t.DurationDays, t.DurationHours));
                    var allowed = preds[t.Id].Max(d => ProjectTask.Allowed(byId[d.TaskId].StartMoment, byId[d.TaskId].EndMoment, d.Type, d.LagDays, t.DurationDays, t.DurationHours, !byId[d.TaskId].IsHourly));
                    if (ProjectTask.StartsTooEarly(t.StartMoment, t.DurationDays, t.DurationHours, allowed))
                    {
                        if (!string.IsNullOrEmpty(t.Parts))
                        {
                            // A split task moves as a whole (its parts shift by the same working days).
                            t.Parts = ProjectTask.ShiftParts(t.Parts, t.StartMoment, earliest);
                            t.StartDate = ProjectTask.ParseParts(t.Parts) is { Count: > 0 } ps ? ps[0].Start : earliest;
                        }
                        else
                        {
                            t.StartDate = earliest;
                            if (t.IsHourly) t.DurationDays = ProjectTask.DaysFor(t.StartDate, t.DurationHours);
                        }
                    }
                    resolved.Add(t.Id);
                }
            }
        }

        FitPhases(tasks);
        db.SaveChanges();
    }

    /// <summary>Each phase stretches from its first task's start to its last task's finish.</summary>
    public static void FitPhases(List<ProjectTask> tasks)
    {
        foreach (var ph in tasks.Where(t => t.IsPhase))
        {
            var kids = tasks.Where(t => t.ParentTaskId == ph.Id && !t.IsPhase).ToList();
            if (kids.Count == 0) continue;
            var start = kids.Min(k => k.StartDate).Date;
            var end = kids.Max(k => k.IsHourly ? ProjectTask.Moments(k.StartDate, k.DurationDays, k.DurationHours).end.Date : k.EndDate);
            int days = 1;
            while (ShopCalendar.EndDate(start, days) < end.Date && days < 2000) days++;
            if (ph.StartDate != start) ph.StartDate = start;
            if (ph.DurationDays != days) ph.DurationDays = days;
            if (ph.DurationHours != 0) ph.DurationHours = 0;
            var total = kids.Sum(k => k.DurationDays);
            var pct = total > 0 ? (int)System.Math.Round(kids.Sum(k => (double)k.PercentComplete * k.DurationDays) / total) : 0;
            if (ph.PercentComplete != pct) ph.PercentComplete = pct;
        }
    }
}
