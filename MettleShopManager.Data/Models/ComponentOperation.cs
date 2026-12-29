namespace MettleShopManager.Models;

/// <summary>One step a component's pieces go through, e.g. Cut 1.5 min, Weld 4 min on half the
/// pieces, Drill detail, Deburr, Install inserts. Time is per piece that gets the step.</summary>
public class ComponentOperation
{
    public int Id { get; set; }
    public int ComponentId { get; set; }
    public FabricationComponent? Component { get; set; }
    public string Step { get; set; } = "Cut";
    public decimal MinutesPerPiece { get; set; }
    /// <summary>Share of the pieces that get this step (100 = every piece; 50 = half of them).</summary>
    public decimal SharePercent { get; set; } = 100;
    public int SortOrder { get; set; }

    /// <summary>Average minutes per piece for this step (time x share of pieces).</summary>
    public decimal EffectiveMinutes => System.Math.Round(MinutesPerPiece * SharePercent / 100m, 4);

    /// <summary>Total minutes per piece over all steps.</summary>
    public static decimal Total(System.Collections.Generic.IEnumerable<ComponentOperation> ops)
    {
        decimal t = 0;
        foreach (var o in ops) t += o.EffectiveMinutes;
        return t;
    }
}
