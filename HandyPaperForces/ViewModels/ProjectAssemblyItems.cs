using System;
using System.Collections.Generic;
using System.Linq;
using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

/// <summary>An assembly placed on a project (in the project editor).</summary>
public class ProjectAssemblyItem
{
    public int? AssemblyId { get; set; }
    public string Name { get; set; } = "";
    public decimal Quantity { get; set; } = 1;
    public DateTime AddedAt { get; set; } = DateTime.Now;
    public decimal TotalHours { get; set; }
    public int TaskCount { get; set; }
    public override string ToString() => Quantity == 1 ? Name : $"{Name} x{Quantity:0.##}";
}

/// <summary>A component line on a project (in the project editor).</summary>
public class ProjectComponentItem
{
    public ProjectAssemblyItem? FromAssembly { get; set; }
    public int? ComponentId { get; set; }
    public string Name { get; set; } = "";
    public string Group { get; set; } = "";
    public string Style { get; set; } = "";
    public decimal MinutesPerUnit { get; set; }
    public decimal Quantity { get; set; }
    public decimal TotalHours => MinutesPerUnit * Quantity / 60m;
    public string AssemblyName => FromAssembly?.Name ?? "";
}

/// <summary>Turns an assembly into project tasks: its own task list, or (if it has none)
/// one task per operation built from its components' times.</summary>
public static class AssemblyPlanner
{
    private static readonly string[] OperationOrder = { "Cut", "Bend", "Drill", "Weld", "Grind", "Assemble", "Finish", "Paint", "Other" };

    public static List<(string Name, decimal HoursPerAssembly)> TaskPlan(Assembly a)
    {
        if (a.Tasks.Count > 0)
            return a.Tasks.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).Select(t => (t.Name, t.HoursPerAssembly)).ToList();

        return a.Components
            .GroupBy(c => string.IsNullOrWhiteSpace(c.Component?.Style) ? "Other" : c.Component!.Style)
            .OrderBy(g => { var i = Array.IndexOf(OperationOrder, g.Key); return i < 0 ? 99 : i; })
            .Select(g => (g.Key, Math.Max(0.25m, Math.Round(g.Sum(c => c.TotalMinutes) / 60m, 2, System.MidpointRounding.AwayFromZero))))
            .ToList();
    }
}
