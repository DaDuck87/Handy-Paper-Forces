using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

/// <summary>
/// Plans the whole shop automatically.
///  * Every project has one person by default: the shop's shared worker. Projects queue for that person in
///    start-date order, and a project further down the queue fills any time the ones above leave free.
///  * Extra workers added to a project work only that project; each takes the next task that is ready,
///    so tasks run side by side (each task keeps its full hours).
///  * Tasks with a locked date (truck loading, travel, install, anything pinned) stay where they are and
///    take that time from the project's people; other work is fitted around them, split over days if needed.
///  * A finished task frees its people at the moment it actually finished, so the next task moves up.
///  * Nothing that hasn't started is planned before now.
/// </summary>
public static class ShopScheduler
{
    private sealed class Worker
    {
        public readonly List<(DateTime S, DateTime E)> Busy = new();
        public bool IsFree(DateTime s, DateTime e) => Busy.All(b => b.E <= s || b.S >= e);
        public void Take(IEnumerable<(DateTime S, DateTime E)> pieces) { Busy.AddRange(pieces); Busy.Sort((a, b) => a.S.CompareTo(b.S)); }
    }

    public static bool IsFinished(ProjectTask t) => t.PercentComplete >= 100 || t.Status is "Done" or "Complete" or "Completed";

    /// <summary>Once, when the planner first arrives: whole-day tasks the user had placed later than their links
    /// needed (a gap left on purpose, like a set day for corners or a delivery) keep their dates.</summary>
    public static void FirstRunLocks()
    {
        var marker = System.IO.Path.Combine(AppDbContext.DataFolder, "planner-locks.txt");
        if (System.IO.File.Exists(marker)) return;
        using (var db = new AppDbContext())
        {
            foreach (var p in db.Projects.Include(p => p.Tasks).ToList())
            {
                var byId = p.Tasks.ToDictionary(t => t.Id);
                // Only the work leading straight into a locked truck load (e.g. a set day for corners).
                var intoTruck = p.Tasks.Where(t => t.LockedDate).SelectMany(t => t.Dependencies().Select(d => d.TaskId)).ToHashSet();
                foreach (var t in p.Tasks.Where(t => intoTruck.Contains(t.Id) && !t.IsPhase && !t.IsHourly && !t.LockedDate && !IsFinished(t) && string.IsNullOrEmpty(t.Parts)))
                {
                    var deps = t.Dependencies().Where(d => byId.ContainsKey(d.TaskId)).ToList();
                    if (deps.Count == 0) continue;
                    var earliest = deps.Max(d => ProjectTask.Bound(byId[d.TaskId].StartMoment, byId[d.TaskId].EndMoment, d.Type, d.LagDays, t.DurationDays, 0));
                    if (t.StartDate.Date > earliest.Date) t.LockedDate = true;
                }
            }
            db.SaveChanges();
        }
        System.IO.File.WriteAllText(marker, DateTime.Now.ToString("O"));
    }

    /// <summary>Plans every active project in the database and saves the new dates.</summary>
    public static void RunAll(DateTime? now = null)
    {
        using var db = new AppDbContext();
        var projects = db.Projects.Include(p => p.Tasks)
            .Where(p => p.Status != "Completed" && p.Status != "Cancelled")
            .ToList();
        Plan(projects, now ?? DateTime.Now);
        db.SaveChanges();
    }

    /// <summary>Plans the given projects (with their tasks loaded) in place.</summary>
    public static void Plan(List<Project> projects, DateTime now)
    {
        now = RoundUp(now);
        var shared = new Worker();
        var crews = new Dictionary<int, List<Worker>>();
        var ordered = projects.Where(p => p.Tasks.Count > 0).OrderBy(p => p.StartDate).ThenBy(p => p.Number).ThenBy(p => p.Id).ToList();
        foreach (var p in ordered)
        {
            var crew = new List<Worker> { shared };
            for (int k = 1; k < Math.Max(1, p.Workers); k++) crew.Add(new Worker());
            crews[p.Id] = crew;
        }

        // Finish times known so far (task id -> start, end).
        var placed = new Dictionary<int, (DateTime S, DateTime E)>();

        // 1. Finished tasks: they end when they actually finished.
        foreach (var p in ordered)
            foreach (var t in p.Tasks.Where(t => !t.IsPhase && IsFinished(t)))
            {
                if (t.ActualFinish is DateTime af)
                {
                    if (t.IsHourly && string.IsNullOrEmpty(t.Parts))
                    {
                        var s = t.StartMoment;
                        if (af <= s) { t.StartDate = ShopCalendar.SubtractWorkHours(af, Math.Max(0.25m, t.DurationHours)); s = t.StartDate; }
                        var h = WorkHoursBetween(s, af);
                        if (h > 0) { t.DurationHours = h; t.DurationDays = ProjectTask.DaysFor(t.StartDate, h); }
                    }
                    placed[t.Id] = (t.StartMoment, af);
                }
                else placed[t.Id] = (t.StartMoment, t.EndMoment);
            }

        // 2. Locked tasks, and work already under way, stay put and take their time from the project's people.
        foreach (var p in ordered)
            foreach (var t in p.Tasks.Where(t => !t.IsPhase && !IsFinished(t)))
            {
                bool underway = !t.LockedDate && (t.PercentComplete > 0 || t.Status == "In progress") && t.StartMoment < now;
                if (!t.LockedDate && !underway) continue;
                var pieces = Occupied(t);
                placed[t.Id] = (t.StartMoment, pieces.Count > 0 ? pieces[^1].E : t.EndMoment);
                if (t.IsMilestone) continue;
                if (t.LockedDate) foreach (var w in crews[p.Id]) w.Take(pieces);   // the whole crew is on it (truck, trip)
                else BestWorker(crews[p.Id], pieces).Take(pieces);
            }

        // 3. Everything else, project by project in queue order, each task as early as its links and people allow.
        foreach (var p in ordered)
        {
            var open = p.Tasks.Where(t => !t.IsPhase && !placed.ContainsKey(t.Id)).ToList();
            var byId = p.Tasks.ToDictionary(t => t.Id);
            var order = Topological(open, byId);
            // Nothing starts before the project's own start date.
            var projectStart = ShopCalendar.NextWorkMoment(p.StartDate.Date + ShopCalendar.OpenOn(p.StartDate));
            foreach (var t in order)
            {
                var earliest = projectStart > now ? projectStart : now;
                foreach (var d in t.Dependencies())
                {
                    if (!byId.ContainsKey(d.TaskId) || !placed.TryGetValue(d.TaskId, out var pr)) continue;
                    var b = ProjectTask.Bound(pr.S, pr.E, d.Type, d.LagDays, 1, 1m);
                    if (b > earliest) earliest = b;
                }
                if (t.IsMilestone)
                {
                    t.StartDate = ShopCalendar.NextWorkMoment(earliest).Date;
                    placed[t.Id] = (t.StartDate, t.StartDate);
                    continue;
                }
                decimal hours = t.EstimatedHours > 0 ? t.EstimatedHours
                    : t.IsHourly ? t.DurationHours
                    : Math.Max(1, t.DurationDays) * ShopCalendar.HoursPerDay;
                if (hours <= 0) hours = ShopCalendar.HoursPerDay;

                // The person who can finish it soonest takes it.
                List<(DateTime S, DateTime E)>? best = null; Worker? who = null;
                foreach (var w in crews[p.Id])
                {
                    var pieces = Fill(w, earliest, hours);
                    if (pieces.Count == 0) continue;
                    if (best == null || pieces[^1].E < best[^1].E) { best = pieces; who = w; }
                }
                if (best == null || who == null) continue;
                who.Take(best);
                Apply(t, best, hours);
                placed[t.Id] = (best[0].S, best[^1].E);
            }
            ScheduleCascadeService.FitPhases(p.Tasks);
        }
    }

    /// <summary>Puts a task on the pieces of time it was given: one block, or split parts when it had to
    /// go around other work (not just nights, weekends and days off).</summary>
    private static void Apply(ProjectTask t, List<(DateTime S, DateTime E)> pieces, decimal hours)
    {
        var start = pieces[0].S;
        var natural = Fill(new Worker(), start, hours);
        bool plain = natural.Count == pieces.Count && natural.Zip(pieces).All(x => x.First.S == x.Second.S && x.First.E == x.Second.E);
        t.DurationHours = hours;
        t.StartDate = start;
        if (plain)
        {
            t.Parts = "";
            t.DurationDays = ProjectTask.DaysFor(start, hours);
        }
        else
        {
            t.Parts = ProjectTask.FormatParts(pieces.Select(x => (x.S, Math.Round((decimal)(x.E - x.S).TotalHours, 2))));
            t.DurationDays = Math.Max(1, ProjectTask.WorkDaysBetween(pieces[0].S, pieces[^1].E) + 1);
        }
    }

    /// <summary>The time a locked or under-way task takes from its people: its hours (or estimated hours,
    /// for a whole-day task shorter than its days) from its start, or its whole days.</summary>
    private static List<(DateTime S, DateTime E)> Occupied(ProjectTask t)
    {
        if (!string.IsNullOrEmpty(t.Parts))
            return ProjectTask.ParseParts(t.Parts).SelectMany(p => Fill(new Worker(), ShopCalendar.NextWorkMoment(p.Start), p.Hours)).ToList();
        if (t.IsHourly) return Fill(new Worker(), t.StartMoment, t.DurationHours);
        // A kept date on a day off (travel on a weekend): the crew is away for the whole stretch.
        if (!ShopCalendar.IsWorkDay(t.StartDate.Date)) return new List<(DateTime S, DateTime E)> { (t.StartMoment, t.EndMoment) };
        decimal dayHours = 0;
        for (int k = 0; k < Math.Max(1, t.DurationDays); k++) dayHours += ShopCalendar.HoursOn(ShopCalendar.AddWorkDays(t.StartDate.Date, k));
        var h = t.EstimatedHours > 0 && t.EstimatedHours < dayHours ? t.EstimatedHours : dayHours;
        return Fill(new Worker(), t.StartMoment, h);
    }

    /// <summary>Working time a person has free from <paramref name="from"/> until <paramref name="hours"/> are done.</summary>
    private static List<(DateTime S, DateTime E)> Fill(Worker w, DateTime from, decimal hours)
    {
        var pieces = new List<(DateTime S, DateTime E)>();
        var t = from;
        var left = (double)hours;
        for (int guard = 0; left > 1e-6 && guard < 4000; guard++)
        {
            t = ShopCalendar.NextWorkMoment(t);
            var close = t.Date + ShopCalendar.CloseOn(t);
            if (t >= close) { t = t.Date.AddDays(1); continue; }
            var block = w.Busy.FirstOrDefault(b => b.S <= t && b.E > t);
            if (block != default) { t = block.E; continue; }
            var next = w.Busy.Where(b => b.S > t && b.S < close).Select(b => b.S).DefaultIfEmpty(close).Min();
            var room = (next - t).TotalHours;
            var use = Math.Min(room, left);
            var end = t.AddMinutes(Math.Round(use * 60));
            if (end > t) pieces.Add((t, end));
            left -= use;
            t = end;
        }
        // Back-to-back pieces on the same day become one.
        var merged = new List<(DateTime S, DateTime E)>();
        foreach (var p in pieces)
            if (merged.Count > 0 && merged[^1].E == p.S) merged[^1] = (merged[^1].S, p.E); else merged.Add(p);
        return merged;
    }

    private static Worker BestWorker(List<Worker> crew, List<(DateTime S, DateTime E)> pieces)
        => crew.FirstOrDefault(w => pieces.All(p => w.IsFree(p.S, p.E))) ?? crew[0];

    /// <summary>Tasks in an order where each comes after the tasks it waits on; ties go by the current plan.</summary>
    private static List<ProjectTask> Topological(List<ProjectTask> open, Dictionary<int, ProjectTask> byId)
    {
        var set = open.Select(t => t.Id).ToHashSet();
        var done = new HashSet<int>();
        var result = new List<ProjectTask>();
        var pending = open.OrderBy(t => t.StartMoment).ThenBy(t => t.SortOrder).ThenBy(t => t.Id).ToList();
        for (int pass = 0; pass <= open.Count && pending.Count > 0; pass++)
        {
            foreach (var t in pending.ToList())
            {
                if (t.Dependencies().Any(d => set.Contains(d.TaskId) && !done.Contains(d.TaskId))) continue;
                result.Add(t); done.Add(t.Id); pending.Remove(t);
                break;   // re-check from the top so the earliest ready task always goes next
            }
        }
        result.AddRange(pending);   // a loop of links: plan the rest in their current order
        return result;
    }

    /// <summary>Working hours between two moments (shop hours only).</summary>
    public static decimal WorkHoursBetween(DateTime a, DateTime b)
    {
        if (b <= a) return 0;
        double h = 0;
        var t = a;
        for (int guard = 0; t < b && guard < 4000; guard++)
        {
            t = ShopCalendar.NextWorkMoment(t);
            if (t >= b) break;
            var close = t.Date + ShopCalendar.CloseOn(t);
            var end = close < b ? close : b;
            if (end > t) h += (end - t).TotalHours;
            t = close;
        }
        return Math.Round((decimal)h, 2);
    }

    private static DateTime RoundUp(DateTime t)
    {
        var m = (int)Math.Ceiling(t.TimeOfDay.TotalMinutes / 15.0) * 15;
        return t.Date.AddMinutes(m);
    }
}
