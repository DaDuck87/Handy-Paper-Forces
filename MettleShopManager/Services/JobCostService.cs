using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

public class InvoiceCostRow
{
    public Document Invoice { get; init; } = null!;
    public string Number => "#" + Invoice.Number;
    public string Customer => Invoice.CustomerName;
    public string Project { get; init; } = "";
    public decimal Billed { get; init; }
    public decimal Expenses { get; init; }
    public decimal Labor { get; init; }
    public decimal Profit => Billed - Expenses - Labor;
    public string Margin => Billed != 0 ? $"{Math.Round(Profit / Billed * 100)}%" : "—";
}

public class ProjectCostRow
{
    public string Project { get; init; } = "";
    public string Client { get; init; } = "";
    public decimal Billed { get; init; }
    public decimal Received { get; init; }
    public decimal Expenses { get; init; }
    public decimal Labor { get; init; }
    public decimal Hours { get; init; }
    public decimal Profit => Billed - Expenses - Labor;
}

public class UnbilledWoRow
{
    public string WorkOrder { get; init; } = "";
    public string Customer { get; init; } = "";
    public decimal Hours { get; init; }
    public decimal Labor { get; init; }
}

/// <summary>
/// Job costing with the original app's rules: billed = invoice subtotal (before tax). Expenses
/// assigned to an invoice, and labor on the work order an invoice bills, count in full for that
/// invoice. Costs charged to a project but not to a specific invoice are shared across that
/// project's invoices by invoice size. Labor = hours x job labor rate (see LaborCostService).
/// </summary>
public class JobCostData
{
    public List<InvoiceCostRow> Invoices { get; } = new();
    public List<ProjectCostRow> Projects { get; } = new();
    public List<UnbilledWoRow> UnbilledWorkOrders { get; } = new();
    public int OrphanEntries { get; private set; }
    public decimal OrphanHours { get; private set; }

    public static JobCostData Build(int year)
    {
        var r = new JobCostData();
        using var db = new AppDbContext();
        var co = db.Companies.Find(1) ?? new Company();
        var invoices = db.Documents.Include(d => d.Items).Include(d => d.Payments).Include(d => d.Project)
            .Where(d => d.Type == DocType.Invoice).ToList();
        var expenses = db.Expenses.ToList();
        var wos = db.WorkOrders.Include(w => w.Client).ToList();
        var woById = wos.ToDictionary(w => w.Id);
        var time = db.TimeClockEntries.ToList().Where(t => t.Hours > 0).ToList();
        var rates = LaborCostService.BuildRates(time, wos, co);
        decimal Cost(TimeClockEntry t) => t.Hours * (rates.TryGetValue(t.Id, out var x) ? x : 0);
        var invByWo = invoices.Where(d => d.WorkOrderId != null).GroupBy(d => d.WorkOrderId!.Value).ToDictionary(g => g.Key, g => g.First());
        var invById = invoices.ToDictionary(d => d.Id);

        int? TimeProject(TimeClockEntry t) => t.ProjectId ?? (t.WorkOrderId is int w && woById.TryGetValue(w, out var wo) ? wo.ProjectId : null);
        int? ExpProject(Expense e) => e.ProjectId ?? (e.DocumentId is int d && invById.TryGetValue(d, out var inv) ? inv.ProjectId : null);

        // Direct costs per invoice, and pooled costs per project.
        var expDirect = new Dictionary<int, decimal>();
        var labDirect = new Dictionary<int, decimal>();
        var poolE = new Dictionary<int, decimal>();
        var poolL = new Dictionary<int, decimal>();
        void Add(Dictionary<int, decimal> m, int k, decimal v) => m[k] = (m.TryGetValue(k, out var o) ? o : 0) + v;
        foreach (var e in expenses)
        {
            if (e.DocumentId is int d && invById.ContainsKey(d)) Add(expDirect, d, e.Amount);
            else if (ExpProject(e) is int p) Add(poolE, p, e.Amount);
        }
        foreach (var t in time)
        {
            if (t.WorkOrderId is int w && invByWo.TryGetValue(w, out var inv)) Add(labDirect, inv.Id, Cost(t));
            else if (TimeProject(t) is int p) Add(poolL, p, Cost(t));
            else { r.OrphanEntries++; r.OrphanHours += t.Hours; }
        }
        var projTotals = invoices.Where(d => d.ProjectId != null).GroupBy(d => d.ProjectId!.Value).ToDictionary(g => g.Key, g => g.Sum(d => d.Subtotal));
        var projCounts = invoices.Where(d => d.ProjectId != null).GroupBy(d => d.ProjectId!.Value).ToDictionary(g => g.Key, g => g.Count());

        foreach (var d in invoices.Where(d => d.Date.Year == year))
        {
            var exp = expDirect.TryGetValue(d.Id, out var a) ? a : 0;
            var lab = labDirect.TryGetValue(d.Id, out var b) ? b : 0;
            if (d.ProjectId is int p)
            {
                var tot = projTotals[p];
                var share = tot > 0 ? d.Subtotal / tot : 1m / projCounts[p];
                exp += share * (poolE.TryGetValue(p, out var pe) ? pe : 0);
                lab += share * (poolL.TryGetValue(p, out var pl) ? pl : 0);
            }
            r.Invoices.Add(new InvoiceCostRow { Invoice = d, Project = d.Project?.Name ?? "", Billed = d.Subtotal, Expenses = Math.Round(exp, 2, System.MidpointRounding.AwayFromZero), Labor = Math.Round(lab, 2, System.MidpointRounding.AwayFromZero) });
        }
        r.Invoices.Sort((x, y) => y.Profit.CompareTo(x.Profit));

        foreach (var p in db.Projects.Include(p => p.Client).ToList())
        {
            var billed = invoices.Where(d => d.ProjectId == p.Id).ToList();
            var exp = expenses.Where(e => ExpProject(e) == p.Id).Sum(e => e.Amount);
            var labT = time.Where(t => TimeProject(t) == p.Id).ToList();
            var row = new ProjectCostRow
            {
                Project = p.Name, Client = p.Client?.Name ?? "", Billed = billed.Sum(d => d.Subtotal), Received = billed.Sum(d => d.AmountPaid),
                Expenses = exp, Labor = Math.Round(labT.Sum(Cost), 2, System.MidpointRounding.AwayFromZero), Hours = Math.Round(labT.Sum(t => t.Hours), 2, System.MidpointRounding.AwayFromZero),
            };
            if (row.Billed != 0 || row.Expenses != 0 || row.Labor != 0) r.Projects.Add(row);
        }

        foreach (var g in time.Where(t => t.WorkOrderId != null).GroupBy(t => t.WorkOrderId!.Value))
        {
            if (invByWo.ContainsKey(g.Key) || !woById.TryGetValue(g.Key, out var wo)) continue;
            r.UnbilledWorkOrders.Add(new UnbilledWoRow
            {
                WorkOrder = $"WO:{wo.Number} {wo.Job}", Customer = wo.Client?.Name ?? "",
                Hours = Math.Round(g.Sum(t => t.Hours), 2, System.MidpointRounding.AwayFromZero), Labor = Math.Round(g.Sum(Cost), 2, System.MidpointRounding.AwayFromZero),
            });
        }
        return r;
    }
}
