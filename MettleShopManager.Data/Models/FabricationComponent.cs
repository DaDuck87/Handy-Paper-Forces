using System.Linq;

namespace MettleShopManager.Models;

// One reusable "component" in the Manufacturing Time Estimator's library: a standard
// operation (cutting a flat bar, welding a joint, powder coating a part, etc.) with a
// known time-per-unit, organized by a free-text Group and a fabrication Style.
public class FabricationComponent
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Group { get; set; } = ""; // e.g. "Framing", "Shelving", "Finishing"
    public string Style { get; set; } = "Cut"; // Cut, Bend, Weld, Drill, Grind, Assemble, Finish, Paint, Other
    /// <summary>Total manufacturing time per piece. When the component has <see cref="Operations"/>,
    /// this is kept equal to their total.</summary>
    public decimal MinutesPerUnit { get; set; } = 1;

    /// <summary>The steps each piece goes through (cut, weld, drill detail, deburr, inserts...), each
    /// with its own time. Empty = the whole time is one step (<see cref="Style"/>).</summary>
    public System.Collections.Generic.List<ComponentOperation> Operations { get; set; } = new();

    /// <summary>Steps for lists, e.g. "Cut 1.5 · Weld 4 (50%)".</summary>
    public string StepsLabel => string.Join(" · ", Operations.OrderBy(o => o.SortOrder).ThenBy(o => o.Id)
        .Select(o => $"{o.Step} {o.MinutesPerPiece:0.##}" + (o.SharePercent != 100 ? $" ({o.SharePercent:0.##}%)" : "")));

    /// <summary>Minutes per piece by step: the operations, or the whole time as one step.</summary>
    public System.Collections.Generic.List<(string Step, decimal Minutes)> Breakdown()
        => Operations.Count > 0
            ? Operations.OrderBy(o => o.SortOrder).ThenBy(o => o.Id).Select(o => (o.Step, o.EffectiveMinutes)).ToList()
            : new() { (string.IsNullOrWhiteSpace(Style) ? "Other" : Style, MinutesPerUnit) };
    public string Notes { get; set; } = "";

    // ---- System estimator (how this component scales on a system estimate) ----
    public decimal QtyPer { get; set; } = 1;            // quantity per panel / unit / structure / job
    public string ScalesBy { get; set; } = "Manual only"; // Panels, Units, Structures, Job, Manual only
    public bool StructuresOnly { get; set; }            // only counts when Structures > 0
    public bool OversizeOnly { get; set; }              // only counts when a panel side is over 144"
    public int? SystemTypeId { get; set; }              // null = applies to every system
    public SystemType? SystemType { get; set; }

    public override string ToString() => Name;
}
