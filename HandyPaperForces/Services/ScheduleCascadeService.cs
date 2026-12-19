using System.Collections.Generic;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.Services;

public static class ScheduleCascadeService
{
    /// <summary>
    /// Recomputes StartDate for every task in the project that depends on another task:
    /// StartDate = predecessor.EndDate + 1 day. Root tasks (no DependsOnTaskId) keep
    /// whatever start date was entered for them. Walks the dependency chain in order,
    /// so a change to a root task cascades through everything that follows it.
    /// </summary>
    public static void Recalculate(int projectId)
    {
        using var db = new AppDbContext();
        var tasks = db.ProjectTasks.Where(t => t.ProjectId == projectId).ToList();
        if (tasks.Count == 0) return;

        var byId = tasks.ToDictionary(t => t.Id);
        var resolved = new HashSet<int>();

        // Root tasks are already "resolved" as-is.
        foreach (var t in tasks.Where(t => t.DependsOnTaskId == null))
            resolved.Add(t.Id);

        // Repeatedly resolve any task whose predecessor has already been resolved.
        // Bounded by tasks.Count to tolerate an accidental dependency cycle without hanging.
        for (int pass = 0; pass < tasks.Count && resolved.Count < tasks.Count; pass++)
        {
            foreach (var t in tasks)
            {
                if (resolved.Contains(t.Id)) continue;
                if (t.DependsOnTaskId is int predId && byId.TryGetValue(predId, out var pred) && resolved.Contains(predId))
                {
                    t.StartDate = ShopCalendar.NextWorkDay(pred.EndDate.AddDays(1));
                    resolved.Add(t.Id);
                }
            }
        }

        db.SaveChanges();
    }
}
