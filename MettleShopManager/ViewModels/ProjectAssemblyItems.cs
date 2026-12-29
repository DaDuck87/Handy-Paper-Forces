using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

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

/// <summary>Hardware a project needs (in the project editor), from an assembly or system.</summary>
public class ProjectHardwareItem
{
    public ProjectAssemblyItem? FromAssembly { get; set; }
    public int? PartId { get; set; }
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "ea";
    public decimal Quantity { get; set; }
    public string AssemblyName => FromAssembly?.Name ?? "";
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
    public string AssemblyName => FromAssembly?.Name ?? "(added on its own)";
    /// <summary>Added straight to the project (not from an assembly): can be removed on its own.</summary>
    public bool IsDirect => FromAssembly == null;
}

/// <summary>Turns an assembly into project tasks: its own task list, or (if it has none)
/// one task per operation built from its components' times.</summary>
public static class AssemblyPlanner
{
    private static readonly string[] OperationOrder =
        { "Cut", "Bend", "Drill", "Drill detail", "Deburr", "Install inserts", "Weld", "Grind", "Assemble", "Finish", "Paint", "Other" };

    /// <summary>Shop order of a step name (unknown steps go last, in name order).</summary>
    public static int StepRank(string step) { var i = Array.IndexOf(OperationOrder, step); return i < 0 ? 99 : i; }

    /// <summary>One schedule task per step of a part, in the order its steps are listed:
    /// "Cut H-1 Hollow ell", "Drill H-1 Hollow ell"... Hours = the step's minutes per piece x its share of
    /// the pieces x the number of pieces. A part with no steps is one task for its total time.</summary>
    public static List<(string Name, string Step, decimal Hours)> PartTasks(FabricationComponent c, decimal pieces)
        => c.Breakdown()
            .Select(b => ($"{b.Step} {c.Name}".Trim(), b.Step, StepHours(b.Minutes, pieces)))
            .ToList();

    /// <summary>Hours for one step of a part right now (null if the part no longer has that step).</summary>
    public static decimal? CurrentStepHours(FabricationComponent c, string step, decimal pieces)
    {
        var minutes = c.Breakdown().Where(b => string.Equals(b.Step, step, StringComparison.OrdinalIgnoreCase)).Select(b => (decimal?)b.Minutes).Sum();
        return minutes is decimal m && c.Breakdown().Any(b => string.Equals(b.Step, step, StringComparison.OrdinalIgnoreCase)) ? StepHours(m, pieces) : null;
    }

    private static decimal StepHours(decimal minutesPerPiece, decimal pieces)
        => Math.Max(0.25m, Math.Round(minutesPerPiece * pieces / 60m * 4m, 0, MidpointRounding.AwayFromZero) / 4m);   // to the quarter hour

    /// <summary>What it takes to build <paramref name="count"/> of an assembly: its own parts, the assemblies
    /// inside it (each worked out the same way, quantities multiplied down the chain), and its own work.</summary>
    public sealed class BuildNode
    {
        public string Name = "";
        public decimal Count;
        public List<(FabricationComponent Part, decimal Pieces)> Parts = new();
        public List<BuildNode> Inside = new();
        public List<(string Name, decimal Hours)> Work = new();
        public List<(Part Part, decimal Qty)> Hardware = new();
        public string Label => Count == 1 ? Name : $"{Name} x{Count:0.##}";
    }

    public static BuildNode Expand(Assembly a, decimal count, Func<int, Assembly?> find)
        => Expand(a, count, find, new HashSet<int>());

    private static BuildNode Expand(Assembly a, decimal count, Func<int, Assembly?> find, HashSet<int> path)
    {
        var node = new BuildNode { Name = a.Name, Count = count };
        if (!path.Add(a.Id)) return node;   // an assembly can't contain itself (guard against a loop)
        foreach (var sub in a.SubAssemblies.OrderBy(s => s.SortOrder).ThenBy(s => s.Id))
            if ((sub.ChildAssembly ?? find(sub.ChildAssemblyId)) is Assembly child)
                node.Inside.Add(Expand(child, count * sub.Quantity, find, path));
        foreach (var c in a.Components.OrderBy(c => c.SortOrder).ThenBy(c => c.Id))
            if (c.Component != null) node.Parts.Add((c.Component, c.Quantity * count));
        foreach (var h in a.Hardware.OrderBy(h => h.SortOrder).ThenBy(h => h.Id))
            if (h.Part != null) node.Hardware.Add((h.Part, h.Quantity * count));
        foreach (var t in a.Tasks.OrderBy(t => t.SortOrder).ThenBy(t => t.Id))
            node.Work.Add((t.Name, Math.Max(0.25m, t.HoursPerAssembly * count)));
        path.Remove(a.Id);
        return node;
    }

    /// <summary>Would putting <paramref name="childId"/> inside <paramref name="parentId"/> make a loop?</summary>
    public static bool WouldLoop(int parentId, int childId, Func<int, IEnumerable<int>> childrenOf)
    {
        if (parentId == childId) return true;
        var seen = new HashSet<int>();
        var stack = new Stack<int>(new[] { childId });
        while (stack.Count > 0)
        {
            var id = stack.Pop();
            if (id == parentId) return true;
            if (!seen.Add(id)) continue;
            foreach (var c in childrenOf(id)) stack.Push(c);
        }
        return false;
    }

    public static List<(string Name, decimal HoursPerAssembly)> TaskPlan(Assembly a)
    {
        if (a.Tasks.Count > 0)
            return a.Tasks.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).Select(t => (t.Name, t.HoursPerAssembly)).ToList();

        return a.Components.Where(c => c.Component != null)
            .SelectMany(c => c.Component!.Breakdown().Select(b => (b.Step, Minutes: b.Minutes * c.Quantity)))
            .GroupBy(x => x.Step)
            .OrderBy(g => StepRank(g.Key))
            .Select(g => (g.Key, Math.Max(0.25m, Math.Round(g.Sum(x => x.Minutes) / 60m, 2, System.MidpointRounding.AwayFromZero))))
            .ToList();
    }
}
