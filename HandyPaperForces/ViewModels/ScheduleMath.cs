using System;
using System.Collections.Generic;
using System.Linq;
using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

/// <summary>Schedule rules shared by the project editor and the all-projects chart.</summary>
public static class ScheduleMath
{
    /// <summary>Links set the EARLIEST a task may start: a task that would start too early is pushed to
    /// that day, while a later date the user picked (a gap) is kept. Same rules as the save.</summary>
    public static void Cascade(IList<ProjectTaskViewModel> tasks)
    {
        var done = new HashSet<ProjectTaskViewModel>(tasks.Where(t => t.Deps.Count == 0 || t.IsPhase));
        for (int pass = 0; pass <= tasks.Count && done.Count < tasks.Count; pass++)
            foreach (var t in tasks)
            {
                if (done.Contains(t) || !t.Deps.All(d => done.Contains(d.Task) || !tasks.Contains(d.Task))) continue;
                var links = t.Deps.Where(d => tasks.Contains(d.Task)).ToList();
                if (links.Count > 0)
                {
                    var earliest = links.Max(d => ProjectTask.Bound(d.Task.StartMoment, d.Task.EndMoment, d.Type, d.Lag, t.DurationDays, t.DurationHours));
                    var allowed = links.Max(d => ProjectTask.Allowed(d.Task.StartMoment, d.Task.EndMoment, d.Type, d.Lag, t.DurationDays, t.DurationHours, !d.Task.IsHourly));
                    if (ProjectTask.StartsTooEarly(t.StartDate, t.DurationDays, t.DurationHours, allowed))
                    {
                        t.StartDate = earliest;
                        if (t.IsHourly) t.DurationDays = ProjectTask.DaysFor(t.StartDate, t.DurationHours);
                    }
                }
                done.Add(t);
            }
    }

    /// <summary>Phases stretch over the tasks in them, and their % complete follows them.</summary>
    public static void FitPhases(IList<ProjectTaskViewModel> tasks)
    {
        foreach (var ph in tasks.Where(t => t.IsPhase))
        {
            var kids = tasks.Where(t => t.Phase == ph).ToList();
            if (kids.Count == 0) continue;
            var start = kids.Min(k => k.StartDate).Date;
            var end = kids.Max(k => k.EndDate);
            ph.StartDate = start;
            ph.DurationHours = 0;
            ph.DurationDays = PhaseDays(start, end);
            ph.PercentComplete = kids.Sum(k => k.DurationDays) is int total && total > 0
                ? (int)Math.Round(kids.Sum(k => (double)k.PercentComplete * k.DurationDays) / total) : 0;
        }
    }

    /// <summary>Working days from start through end (at least 1).</summary>
    public static int PhaseDays(DateTime start, DateTime end)
    {
        int days = 1;
        while (ShopCalendar.EndDate(start, days) < end.Date && days < 2000) days++;
        return days;
    }
}
