using System;
using System.Collections.Generic;
using System.Linq;

namespace MettleShopManager.Models;

public class TimeEstimate : IVersioned
{
    // Edit-conflict stamp (see IVersioned).
    public int Version { get; set; }
    public string ChangedBy { get; set; } = "";
    public string ChangedSession { get; set; } = "";
    public System.DateTime? ChangedAt { get; set; }

    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;

    public int? ClientId { get; set; }
    public Client? Client { get; set; }

    public decimal LaborRatePerHour { get; set; }               // first person on the job
    public decimal AdditionalLaborRatePerHour { get; set; }     // each additional person
    public int CrewSize { get; set; } = 1;
    public string Notes { get; set; } = "";

    public List<TimeEstimateItem> Items { get; set; } = new();

    // ---- System estimator inputs ----
    public bool UseSystemCalculator { get; set; }
    public int? SystemTypeId { get; set; }
    public SystemType? SystemType { get; set; }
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
    public string ExcludedComponentIds { get; set; } = "";
    public decimal CalculatedHours { get; set; }        // system calculator total, saved with the estimate
    public int? ProjectId { get; set; }
    /// <summary>The estimate (quote) this time estimate belongs to -- old app: "Time &amp; Parts Estimate" inside an estimate.</summary>
    public int? DocumentId { get; set; }
    public Project? Project { get; set; }

    public decimal TotalMinutes => Items.Sum(i => i.TotalMinutes) + (UseSystemCalculator ? CalculatedHours * 60m : 0);
    public decimal TotalHours => TotalMinutes / 60m;
    public decimal TotalCost => TotalHours * (LaborRatePerHour + Math.Max(0, CrewSize - 1) * AdditionalLaborRatePerHour);
}
