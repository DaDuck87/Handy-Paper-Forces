using System;
using System.Collections.Generic;
using System.Linq;

namespace HandyPaperForces.Models;

/// <summary>
/// A type of system the shop builds (Signature System, Perfect Fit System, ...). Components can be
/// tied to one system, and each system stores the estimator inputs you entered once ("default
/// template") so picking it on a new estimate fills everything in.
/// </summary>
public class SystemType
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public string Notes { get; set; } = "";

    // Saved default estimator inputs.
    public decimal Width { get; set; } = 96;      // panel width, inches
    public decimal Height { get; set; } = 168;    // panel height, inches
    public decimal MultSingle { get; set; } = 1;
    public decimal MultDouble { get; set; } = 2;
    public decimal MultTriple { get; set; } = 3;
    public decimal QtySingle { get; set; } = 1;
    public decimal QtyDouble { get; set; }
    public decimal QtyTriple { get; set; }
    public decimal Structures { get; set; }
    public decimal ShopHours { get; set; } = 8;
    public decimal Workers { get; set; } = 1;
    public string ExcludedComponentIds { get; set; } = "";  // comma list of unchecked components

    public override string ToString() => Name;
}

/// <summary>The inputs the system estimator works from (an estimate, or a system's saved default).</summary>
public class EstimatorInputs
{
    public int? SystemTypeId { get; set; }
    public decimal Width { get; set; } = 96;
    public decimal Height { get; set; } = 168;
    public decimal MultSingle { get; set; } = 1;
    public decimal MultDouble { get; set; } = 2;
    public decimal MultTriple { get; set; } = 3;
    public decimal QtySingle { get; set; } = 1;
    public decimal QtyDouble { get; set; }
    public decimal QtyTriple { get; set; }
    public decimal Structures { get; set; }
    public decimal ShopHours { get; set; } = 8;
    public decimal Workers { get; set; } = 1;
    public HashSet<int> Excluded { get; set; } = new();

    public static HashSet<int> ParseIds(string? csv) =>
        (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s.Trim(), out var i) ? i : 0).Where(i => i > 0).ToHashSet();

    public static string FormatIds(IEnumerable<int> ids) => string.Join(",", ids.OrderBy(i => i));
}

public class EstimatorLine
{
    public FabricationComponent Component { get; set; } = null!;
    public bool Included { get; set; }
    public bool Counts { get; set; }          // passes system / structures / oversize rules
    public decimal Qty { get; set; }
    public decimal Minutes { get; set; }
    public decimal Hours => Minutes / 60m;
    public string Reason { get; set; } = "";  // why it doesn't count, if it doesn't
}

public class EstimatorResult
{
    public decimal Units { get; set; }
    public decimal Panels { get; set; }
    public decimal Structures { get; set; }
    public decimal LongSide { get; set; }
    public List<EstimatorLine> Lines { get; set; } = new();
    public decimal TotalHours => Lines.Sum(l => l.Hours);
    public decimal ShopDays { get; set; }
    public decimal CrewDays { get; set; }
}

/// <summary>Same math as the original app's Manufacturing Time Estimator.</summary>
public static class SystemEstimator
{
    public const decimal OversizeInches = 144m;
    public static readonly string[] ScalesByOptions = { "Panels", "Units", "Structures", "Job", "Manual only" };

    public static bool UsesCalculator(FabricationComponent c) =>
        !string.IsNullOrWhiteSpace(c.ScalesBy) && c.ScalesBy != "Manual only";

    public static EstimatorResult Calculate(IEnumerable<FabricationComponent> library, EstimatorInputs e)
    {
        var r = new EstimatorResult
        {
            Units = e.QtySingle + e.QtyDouble + e.QtyTriple,
            Panels = e.MultSingle * e.QtySingle + e.MultDouble * e.QtyDouble + e.MultTriple * e.QtyTriple,
            Structures = e.Structures,
            LongSide = Math.Max(e.Width, e.Height),
        };

        foreach (var c in library.Where(UsesCalculator))
        {
            // Components tied to another system don't apply (blank system = every system).
            if (c.SystemTypeId != null && e.SystemTypeId != null && c.SystemTypeId != e.SystemTypeId) continue;

            var line = new EstimatorLine { Component = c, Included = !e.Excluded.Contains(c.Id), Counts = true };
            if (c.StructuresOnly && !(r.Structures > 0)) { line.Counts = false; line.Reason = "Only counts if Structures > 0"; }
            else if (c.OversizeOnly && !(r.LongSide > OversizeInches)) { line.Counts = false; line.Reason = "Only counts if a panel side is over 144\""; }

            if (line.Included && line.Counts)
            {
                var scale = c.ScalesBy switch
                {
                    "Job" => 1m,
                    "Units" => r.Units,
                    "Structures" => r.Structures,
                    _ => r.Panels,
                };
                line.Qty = c.QtyPer * scale;
                line.Minutes = c.MinutesPerUnit * line.Qty;
            }
            r.Lines.Add(line);
        }

        r.ShopDays = e.ShopHours > 0 ? r.TotalHours / e.ShopHours : 0;
        r.CrewDays = e.Workers > 0 ? r.ShopDays / e.Workers : 0;
        return r;
    }

    /// <summary>The original app's preloaded systems and component list.</summary>
    public static readonly string[] DefaultSystems =
        { "Signature System", "Perfect Fit System", "Free Standing System", "Transporter System", "Signature Panel", "Perfect Fit Panel" };

    /// <summary>Preloaded step breakdowns (step, minutes per piece).</summary>
    public static readonly Dictionary<string, (string Step, decimal Min)[]> DefaultOperations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["H-1 Hollow ell"] = new[] { ("Cut", 1.5m), (OtherWorkStep, 20m) },
    };

    /// <summary>Step times measured since (minutes per piece, share of the pieces): Hollow ell details are
    /// 3.5 min per side, on 1 in 4 pieces one side and 1 in 4 both sides (the other half have welding
    /// details, counted in other work); Clamp bar cuts at 18 seconds a piece (to be checked).</summary>
    public static readonly Dictionary<string, (string Step, decimal Min, decimal Share)[]> StepTimes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["H-1 Hollow ell"] = new[] { ("Cut", 1.5m, 100m), ("Detail, one side", 3.5m, 25m), ("Detail, both sides", 7m, 25m), ("Other work (split into weld, deburr, inserts)", 17.375m, 100m) },
        ["H-2 Clamp bar"] = new[] { ("Cut", 0.3m, 100m), (OtherWorkStep, 5.7m, 100m) },
    };

    /// <summary>Step name for the part of a time that hasn't been split into steps yet.</summary>
    public const string OtherWorkStep = "Other work (split into weld, drill detail, deburr, inserts)";

    // (group, name, minEach, qtyPer, scalesBy, structuresOnly, oversizeOnly, system, note, operation)
    public static readonly (string Group, string Name, decimal Min, decimal QtyPer, string ScalesBy, bool StructOnly, bool Oversize, string System, string Note, string Op)[] DefaultComponents =
    {
        ("Panels", "H-1 Hollow ell", 21.5m, 4, "Panels", false, false, "", "", "Cut"),
        ("Panels", "H-2 Clamp bar", 6, 6, "Panels", false, false, "", "Choose 4 / 6 per panel", "Cut"),
        ("Panels", "H-12 Hollow T", 5, 1, "Panels", false, true, "", "Only counts if panel is over 144\" (12').", "Cut"),
        ("Panels", "Screen", 20, 4, "Panels", false, false, "", "Choose 1 / 2 / 4 per panel", "Assemble"),
        ("Welding", "Frame welding", 45, 1, "Panels", false, false, "", "", "Weld"),
        ("Welding", "Bonding", 15, 1, "Panels", false, false, "", "", "Weld"),
        ("Welding", "Tacking", 30, 1, "Panels", false, false, "", "", "Weld"),
        ("Welding", "Details", 30, 1, "Panels", false, false, "", "", "Weld"),
        ("Steel", "P1000 Guide track", 10, 1, "Units", false, false, "", "", "Cut"),
        ("Steel", "P1000 Floor track", 35, 1, "Units", false, false, "", "", "Cut"),
        ("Steel", "P1001 Cross track", 10, 1, "Units", false, false, "", "", "Cut"),
        ("Structures", "H-58 3x3", 20, 8, "Structures", true, false, "Perfect Fit System", "Only counts if Structures > 0", "Cut"),
        ("Structures", "3x3 routing", 35, 4, "Structures", true, false, "Perfect Fit System", "Only counts if Structures > 0", "Drill"),
        ("Structures", "H-47 Telescoping tube", 20, 1, "Units", true, false, "Perfect Fit System", "Only counts if Structures > 0", "Cut"),
        ("Structures", "H-8 Guide track", 20, 3, "Structures", true, false, "Perfect Fit System", "Only counts if Structures > 0", "Cut"),
        ("Assembly", "PF Blickle wheel assy", 5, 2, "Units", true, false, "Perfect Fit System", "Only counts if Structures > 0", "Assemble"),
        ("Assembly", "PF Guide wheel assy", 10, 3, "Units", true, false, "Perfect Fit System", "Only counts if Structures > 0", "Assemble"),
        ("Assembly", "S-48 PF Hanger assy", 10, 2, "Units", true, false, "Perfect Fit System", "Only counts if Structures > 0", "Assemble"),
        ("Assembly", "PF Floor assy", 10, 1, "Units", true, false, "Perfect Fit System", "Only counts if Structures > 0", "Assemble"),
        ("Assembly", "Signature Blickle wheel assy", 5, 1, "Units", false, false, "Signature System", "", "Assemble"),
        ("Assembly", "Signature Floor assy", 5, 1, "Units", false, false, "Signature System", "", "Assemble"),
        ("Assembly", "S-3 Trolley assy", 10, 2, "Panels", false, false, "Transporter System", "Choose 1 / 2 / 3 / 4 per panel", "Assemble"),
    };
}
