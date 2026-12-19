namespace HandyPaperForces.Models;

// One reusable "component" in the Manufacturing Time Estimator's library: a standard
// operation (cutting a flat bar, welding a joint, powder coating a part, etc.) with a
// known time-per-unit, organized by a free-text Group and a fabrication Style.
public class FabricationComponent
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Group { get; set; } = ""; // e.g. "Framing", "Shelving", "Finishing"
    public string Style { get; set; } = "Cut"; // Cut, Bend, Weld, Drill, Grind, Assemble, Finish, Paint, Other
    public decimal MinutesPerUnit { get; set; } = 1;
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
