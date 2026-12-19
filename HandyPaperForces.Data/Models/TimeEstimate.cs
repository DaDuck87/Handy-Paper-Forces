using System;
using System.Collections.Generic;
using System.Linq;

namespace HandyPaperForces.Models;

public class TimeEstimate
{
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

    public decimal TotalMinutes => Items.Sum(i => i.TotalMinutes);
    public decimal TotalHours => TotalMinutes / 60m;
    public decimal TotalCost => TotalHours * (LaborRatePerHour + Math.Max(0, CrewSize - 1) * AdditionalLaborRatePerHour);
}
