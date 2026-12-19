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

    public decimal LaborRatePerHour { get; set; }
    public string Notes { get; set; } = "";

    public List<TimeEstimateItem> Items { get; set; } = new();

    public decimal TotalMinutes => Items.Sum(i => i.TotalMinutes);
    public decimal TotalHours => TotalMinutes / 60m;
    public decimal TotalCost => TotalHours * LaborRatePerHour;
}
