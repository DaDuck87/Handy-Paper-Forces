using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

/// <summary>Schedule rules shared by the project editor and the all-projects chart.</summary>
public static class ScheduleMath
{
    /// <summary>A finished task (100% or Done) no longer holds back the tasks linked after it.</summary>
    public static bool IsFinished(ProjectTaskViewModel t) => t.PercentComplete >= 100 || t.Status == "Done";

    /// <summary>Links set the EARLIEST a task may start: a task that would start too early is pushed to
    /// that day, while a later date the user picked (a gap) is kept. Same rules as the save.</summary>
    public static void Cascade(IList<ProjectTaskViewModel> tasks)
    {
        // Every task starts on working time (weekends, days off and after-hours starts move forward),
        // except a task with a kept date: travel on a weekend stays on the weekend.
        foreach (var t in tasks.Where(t => !t.IsPhase && !t.IsSplit && !t.LockedDate))
        {
            var ws = ProjectTask.WorkStart(t.StartDate, t.DurationHours);
            if (ws != t.StartDate) t.StartDate = ws;
            if (t.IsHourly) { var d = ProjectTask.DaysFor(t.StartDate, t.DurationHours); if (d != t.DurationDays) t.DurationDays = d; }
        }
        var done = new HashSet<ProjectTaskViewModel>(tasks.Where(t => t.Deps.Count == 0 || t.IsPhase));
        for (int pass = 0; pass <= tasks.Count && done.Count < tasks.Count; pass++)
            foreach (var t in tasks)
            {
                if (done.Contains(t) || !t.Deps.All(d => done.Contains(d.Task) || !tasks.Contains(d.Task) || IsFinished(d.Task))) continue;
                var links = t.Deps.Where(d => tasks.Contains(d.Task) && !IsFinished(d.Task)).ToList();
                if (links.Count > 0)
                {
                    var earliest = links.Max(d => ProjectTask.Bound(d.Task.StartMoment, d.Task.EndMoment, d.Type, d.Lag, t.DurationDays, t.DurationHours));
                    var allowed = links.Max(d => ProjectTask.Allowed(d.Task.StartMoment, d.Task.EndMoment, d.Type, d.Lag, t.DurationDays, t.DurationHours, !d.Task.IsHourly));
                    if (ProjectTask.StartsTooEarly(t.StartDate, t.DurationDays, t.DurationHours, allowed))
                    {
                        t.StartDate = earliest;
                        if (t.IsHourly && !t.IsSplit) t.DurationDays = ProjectTask.DaysFor(t.StartDate, t.DurationHours);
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
            ph.PhaseHasTasks = kids.Count > 0;
            ph.PhaseFirstStart = kids.Count > 0 ? kids.Min(k => k.StartMoment) : null;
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

    /// <summary>
    /// Lines up the remaining work: every task under 100% is placed as early as its links allow, but no
    /// earlier than <paramref name="start"/>, back to back (gaps closed), on working time. Finished tasks
    /// stay put. A task that has no links starts at <paramref name="start"/>.
    /// </summary>
    public static void LineUp(IList<ProjectTaskViewModel> tasks, DateTime start, bool useEstimatedHours = false)
    {
        bool Done(ProjectTaskViewModel t) => IsFinished(t);
        var open = tasks.Where(t => !t.IsPhase && !Done(t)).ToList();
        // Each task takes the time it needs: its estimated hours become its length in shop hours, so
        // the next task picks up in the same day where this one ends.
        if (useEstimatedHours)
            foreach (var t in open.Where(t => !t.IsMilestone && !t.IsSplit && t.EstimatedHours > 0))
            {
                t.DurationHours = t.EstimatedHours;
                t.StartDate = t.StartDate.Date + ShopCalendar.OpenOn(t.StartDate);
                t.DurationDays = ProjectTask.DaysFor(t.StartDate, t.DurationHours);
            }
        var placed = new HashSet<ProjectTaskViewModel>(tasks.Where(t => t.IsPhase || Done(t)));
        for (int pass = 0; pass <= open.Count && placed.Count < tasks.Count; pass++)
            foreach (var t in open)
            {
                if (placed.Contains(t)) continue;
                var links = t.Deps.Where(d => tasks.Contains(d.Task) && !IsFinished(d.Task)).ToList();
                if (links.Any(d => !placed.Contains(d.Task))) continue;
                var earliest = links.Count == 0 ? start
                    : links.Max(d => ProjectTask.Bound(d.Task.StartMoment, d.Task.EndMoment, d.Type, d.Lag, t.DurationDays, t.DurationHours));
                if (earliest < start) earliest = start;
                if (t.IsHourly)
                {
                    t.StartDate = ShopCalendar.NextWorkMoment(earliest);
                    if (!t.IsSplit) t.DurationDays = ProjectTask.DaysFor(t.StartDate, t.DurationHours);
                }
                else
                {
                    // A whole-day task starts on the next whole working day at or after that moment.
                    var day = earliest.TimeOfDay > ShopCalendar.OpenOn(earliest) ? earliest.Date.AddDays(1) : earliest.Date;
                    t.StartDate = ShopCalendar.NextWorkDay(day);
                }
                placed.Add(t);
            }
        FitPhases(tasks);
    }

    /// <summary>Moves a phase that has tasks: every task in it moves by the same number of working days
    /// (keeping its spacing and time of day). A new time of day goes to the phase's first task(s), so the
    /// phase starts then; tasks linked after them follow the usual rules. A phase with no tasks just moves.</summary>
    public static void MovePhase(IList<ProjectTaskViewModel> tasks, ProjectTaskViewModel phase, DateTime newStart)
    {
        var kids = tasks.Where(t => t.Phase == phase && !t.IsPhase).ToList();
        if (kids.Count == 0)
        {
            phase.StartDate = phase.IsHourly ? newStart : newStart.Date;
            return;
        }
        var old = kids.Min(k => k.StartMoment);
        var target = ShopCalendar.NextWorkDay(newStart.Date);
        int n = WorkDaysBetween(old.Date, target);
        if (n != 0)
            foreach (var k in kids)
                k.StartDate = ShopCalendar.AddWorkDays(k.StartDate.Date, n) + k.StartDate.TimeOfDay;
        if (newStart.TimeOfDay != old.TimeOfDay && newStart.TimeOfDay != TimeSpan.Zero)
        {
            var first = kids.Min(k => k.StartMoment);
            foreach (var k in kids.Where(k => k.StartMoment == first && !k.IsMilestone).ToList())
                k.StartTimeText = DateTime.Today.Add(newStart.TimeOfDay).ToString("h:mm tt");
        }
    }

    /// <summary>Signed number of working days from <paramref name="a"/> to <paramref name="b"/>.</summary>
    public static int WorkDaysBetween(DateTime a, DateTime b)
    {
        a = a.Date; b = b.Date;
        if (a == b) return 0;
        int sign = b > a ? 1 : -1, n = 0;
        for (var d = a; d != b && Math.Abs(n) < 5000; )
        {
            d = d.AddDays(sign);
            if (ShopCalendar.IsWorkDay(d)) n += sign;
        }
        return n;
    }

    /// <summary>Working days from start through end (at least 1).</summary>
    public static int PhaseDays(DateTime start, DateTime end)
    {
        int days = 1;
        while (ShopCalendar.EndDate(start, days) < end.Date && days < 2000) days++;
        return days;
    }
}
