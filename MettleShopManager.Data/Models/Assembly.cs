using System;
using System.Collections.Generic;
using System.Linq;

namespace MettleShopManager.Models;

// A reusable assembly (e.g. "Rolling rack bay"): a set of library components with
// quantities, plus the shop tasks needed to build one. Adding an assembly to a project
// copies its components (x quantity) and tasks onto the project.
public class Assembly
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Notes { get; set; } = "";
    public List<AssemblyComponent> Components { get; set; } = new();
    public List<AssemblyTask> Tasks { get; set; } = new();
    /// <summary>Assemblies built into this one (a Unit is made of Panels).</summary>
    public List<AssemblyChild> SubAssemblies { get; set; } = new();
    /// <summary>Bought hardware from inventory (nutserts, screws, adhesive) used in one of these.</summary>
    public List<AssemblyHardware> Hardware { get; set; } = new();

    public decimal MinutesPerAssembly => Components.Sum(c => c.TotalMinutes);
    public decimal HoursPerAssembly => MinutesPerAssembly / 60m;
    public int ComponentCount => Components.Count;
    public int TaskCount => Tasks.Count;
    public override string ToString() => Name;
}

public class AssemblyComponent
{
    public int Id { get; set; }
    public int AssemblyId { get; set; }
    public Assembly? Assembly { get; set; }
    public int ComponentId { get; set; }
    public FabricationComponent? Component { get; set; }
    public decimal Quantity { get; set; } = 1;
    public int SortOrder { get; set; }

    public decimal TotalMinutes => (Component?.MinutesPerUnit ?? 0) * Quantity;
}

/// <summary>An assembly inside another one, with how many go into one of the parent.</summary>
public class AssemblyChild
{
    public int Id { get; set; }
    public int AssemblyId { get; set; }                // the parent
    public Assembly? Assembly { get; set; }
    public int ChildAssemblyId { get; set; }
    public Assembly? ChildAssembly { get; set; }
    public decimal Quantity { get; set; } = 1;          // per one parent
    public int SortOrder { get; set; }
}

/// <summary>An assembly that makes up a system type, with how many go into one system.</summary>
public class SystemTypeAssembly
{
    public int Id { get; set; }
    public int SystemTypeId { get; set; }
    public SystemType? SystemType { get; set; }
    public int AssemblyId { get; set; }
    public Assembly? Assembly { get; set; }
    public decimal Quantity { get; set; } = 1;          // per one system
    public int SortOrder { get; set; }
}

public class AssemblyTask
{
    public int Id { get; set; }
    public int AssemblyId { get; set; }
    public Assembly? Assembly { get; set; }
    public string Name { get; set; } = "";
    public decimal HoursPerAssembly { get; set; } = 1;   // shop hours to do this step for ONE assembly
    public int SortOrder { get; set; }
}

// An assembly added to a project (a copy taken at the time it was added).
public class ProjectAssembly
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int? AssemblyId { get; set; }          // the library assembly it came from (may be deleted later)
    public string Name { get; set; } = "";
    public decimal Quantity { get; set; } = 1;
    public DateTime AddedAt { get; set; } = DateTime.Now;
}

// A component line on a project, usually coming from an assembly.
public class ProjectComponent
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int? ProjectAssemblyId { get; set; }
    public ProjectAssembly? ProjectAssembly { get; set; }
    public int? ComponentId { get; set; }          // library component (may be deleted later)
    public string Name { get; set; } = "";
    public string Group { get; set; } = "";
    public string Style { get; set; } = "";
    public decimal MinutesPerUnit { get; set; }
    public decimal Quantity { get; set; }          // total for the project (per-assembly qty x assemblies)
    public decimal TotalMinutes => MinutesPerUnit * Quantity;
    public decimal TotalHours => TotalMinutes / 60m;
}

/// <summary>An inventory part used in one assembly (bought hardware: nutserts, screws, adhesive...).</summary>
public class AssemblyHardware
{
    public int Id { get; set; }
    public int AssemblyId { get; set; }
    public Assembly? Assembly { get; set; }
    public int PartId { get; set; }
    public Part? Part { get; set; }
    public decimal Quantity { get; set; } = 1;          // per one assembly
    public int SortOrder { get; set; }
}

/// <summary>Hardware a project needs, brought in by an assembly or system added to it.</summary>
public class ProjectHardware
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int? ProjectAssemblyId { get; set; }
    public ProjectAssembly? ProjectAssembly { get; set; }
    public int? PartId { get; set; }               // inventory part (may be deleted later)
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "ea";
    public decimal Quantity { get; set; }          // total for the project
}
