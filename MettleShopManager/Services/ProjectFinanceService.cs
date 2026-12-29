using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

public class CashRow
{
    public DateTime? Date { get; set; }
    public string Kind { get; set; } = "in";       // in, out, labor
    public string Type { get; set; } = "";
    public string What { get; set; } = "";
    public string Party { get; set; } = "";
    public decimal In { get; set; }
    public decimal Out { get; set; }
    public decimal Tax { get; set; }
    public string Category { get; set; } = "Other"; // sheet category for money out
    public decimal Balance { get; set; }
    public string DateText => Date?.ToString("MM/dd/yyyy") ?? "No date";
    public string InText => In != 0 ? In.ToString("C") : "";
    public string OutText => Out != 0 ? Out.ToString("C") : "";
    public string MonthKey => Date?.ToString("yyyy-MM") ?? "none";
    public string MonthLabel => Date?.ToString("MMMM yyyy") ?? "No date";
}

public class SheetCompareRow
{
    public string Category { get; set; } = "";
    public decimal Estimated { get; set; }
    public decimal Committed { get; set; }
    public decimal Actual { get; set; }
    public decimal Remaining => Estimated - Actual - Committed;
    public bool Over => Remaining < -0.005m;
    public string Used => Estimated != 0 ? $"{Math.Round((Actual + Committed) / Estimated * 100)}%"
        : Actual + Committed > 0 ? "unbudgeted" : "—";
}

public class VendorSpendRow
{
    public string Name { get; set; } = "";
    public int Pos { get; set; }
    public decimal Ordered { get; set; }
    public decimal Paid { get; set; }
}

public class CrewTimeRow
{
    public DateTime Date { get; set; }
    public string Employee { get; set; } = "";
    public string Job { get; set; } = "";
    public decimal Hours { get; set; }
    public decimal Rate { get; set; }
    public decimal Cost => Hours * Rate;
    public string Notes { get; set; } = "";
}

public class CrewTotalRow
{
    public string Employee { get; set; } = "";
    public decimal Hours { get; set; }
    public decimal Cost { get; set; }
}

public class PoCommitment
{
    public PurchaseOrder Order { get; set; } = null!;
    public decimal Total { get; set; }
    public decimal Paid { get; set; }
    public decimal Remaining => Math.Max(0, Total - Paid);
}

/// <summary>
/// Everything about one project's money, using the original app's rules (its "pf" helper):
/// money in = payments on the project's invoices, money out = expenses on the project (directly,
/// through one of its invoices, or paid against one of its POs), labor = time-clock hours on the
/// project or its work orders at the job labor rate (not cash), committed = what is still unpaid
/// on the project's open purchase orders.
/// </summary>
public class ProjectFinance
{
    public decimal Billed { get; private set; }
    public decimal Received { get; private set; }
    public decimal SalesTaxReceived { get; private set; }
    public decimal CashOut { get; private set; }
    public decimal LaborCost { get; private set; }
    public decimal LaborHours { get; private set; }
    public decimal Committed { get; private set; }
    public decimal Spent => CashOut + LaborCost;
    public decimal NetCash => Received - CashOut;
    public decimal Owed => Billed - Received;

    public List<CashRow> Ins { get; } = new();
    public List<CashRow> Outs { get; } = new();      // cash out (expenses / vendor payments)
    public List<CashRow> Labor { get; } = new();
    public List<PoCommitment> Pos { get; } = new();
    public List<Document> Invoices { get; } = new();
    public List<CrewTimeRow> Crew { get; } = new();
    public List<ChangeOrder> ApprovedChanges { get; } = new();

    public static ProjectFinance Build(int projectId)
    {
        var f = new ProjectFinance();
        using var db = new AppDbContext();
        var co = db.Companies.Find(1) ?? new Company();

        var invoices = db.Documents.Include(d => d.Items).Include(d => d.Payments)
            .Where(d => d.Type == DocType.Invoice && d.ProjectId == projectId).ToList();
        f.Invoices.AddRange(invoices.OrderBy(d => d.Date));
        var invIds = invoices.Select(d => d.Id).ToHashSet();

        f.ApprovedChanges.AddRange(db.ChangeOrders.AsNoTracking().Include(c => c.Items).Where(c => c.ProjectId == projectId && c.Status == ChangeOrder.Approved).ToList());
        var pos = db.PurchaseOrders.Include(o => o.Items).Include(o => o.Vendor)
            .Where(o => o.ProjectId == projectId && o.Status != "Cancelled").ToList();
        var poIds = pos.Select(o => o.Id).ToHashSet();

        var expenses = db.Expenses.Include(e => e.Vendor).ToList()
            .Where(e => e.ProjectId == projectId || (e.DocumentId is int d && invIds.Contains(d)) || (e.PurchaseOrderId is int p && poIds.Contains(p)))
            .ToList();

        foreach (var inv in invoices)
        {
            // Old app's pf(): billed = invoice totals (with tax), so "still owed" = billed - received
            // (payments include the tax) is the real unpaid balance.
            f.Billed += inv.Total;
            var total = inv.Total;
            foreach (var pay in inv.Payments)
            {
                var tax = total != 0 ? Math.Round(pay.Amount * inv.Tax / total, 2, System.MidpointRounding.AwayFromZero) : 0;
                f.Received += pay.Amount;
                f.SalesTaxReceived += tax;
                f.Ins.Add(new CashRow
                {
                    Date = pay.Date, Kind = "in", Type = "Customer payment",
                    What = string.IsNullOrWhiteSpace(pay.Reference) ? $"Invoice {inv.Number}" : $"Invoice {inv.Number} · {pay.Reference}",
                    Party = inv.CustomerName, In = pay.Amount, Tax = tax,
                });
            }
        }

        var poNumber = pos.ToDictionary(o => o.Id, o => o.Number);
        foreach (var e in expenses)
        {
            f.CashOut += e.Amount;
            var isPo = e.PurchaseOrderId is int pid && poNumber.ContainsKey(pid);
            f.Outs.Add(new CashRow
            {
                Date = e.Date, Kind = "out", Type = isPo ? "Vendor payment" : "Expense",
                What = (isPo ? $"PO PO:{poNumber[e.PurchaseOrderId!.Value]} · " : "") + (string.IsNullOrWhiteSpace(e.Description) ? e.Category : e.Description),
                Party = e.Vendor?.Name ?? e.VendorName, Out = e.Amount,
                Category = ProjectSheetLine.SheetCategory(e.Category),
            });
        }

        foreach (var o in pos)
        {
            var total = o.Total;
            var paid = expenses.Where(e => e.PurchaseOrderId == o.Id).Sum(e => e.Amount);
            f.Pos.Add(new PoCommitment { Order = o, Total = total, Paid = paid });
            f.Committed += Math.Max(0, total - paid);
        }

        // Labor: rates have to be worked out over all time entries (first person on a job rule).
        var wos = db.WorkOrders.ToList();
        var woProject = wos.ToDictionary(w => w.Id, w => w.ProjectId);
        var woNumber = wos.ToDictionary(w => w.Id, w => w.Number);
        var time = db.TimeClockEntries.Include(t => t.Employee).ToList().Where(t => t.Hours > 0).ToList();
        var rates = LaborCostService.BuildRates(time, wos, co);
        foreach (var t in time.OrderBy(t => t.ClockIn))
        {
            int? proj = t.ProjectId ?? (t.WorkOrderId is int w && woProject.TryGetValue(w, out var wp) ? wp : null);
            if (proj != projectId) continue;
            var rate = rates.TryGetValue(t.Id, out var r) ? r : 0;
            var name = t.Employee?.Name ?? "Employee";
            var job = t.WorkOrderId is int wid && woNumber.TryGetValue(wid, out var n) ? $"WO WO:{n}" : "Project";
            f.LaborHours += t.Hours;
            f.LaborCost += t.Hours * rate;
            f.Labor.Add(new CashRow
            {
                Date = t.ClockIn.Date, Kind = "labor", Type = "Labor (not cash)",
                What = $"{name} · {t.Hours:0.##} h · {job}", Party = "Time clock", Out = t.Hours * rate, Category = "Labor",
            });
            f.Crew.Add(new CrewTimeRow { Date = t.ClockIn.Date, Employee = name, Job = job, Hours = t.Hours, Rate = rate, Notes = t.Notes });
        }
        return f;
    }

    /// <summary>Estimate (sheet lines plus the cost of approved change orders) vs. actual by sheet category, with open-PO money as committed.</summary>
    public List<SheetCompareRow> Compare(IEnumerable<ProjectSheetLine> lines)
    {
        var rows = ProjectSheetLine.Categories.Select(c => new SheetCompareRow { Category = c }).ToDictionary(r => r.Category);
        foreach (var l in lines) rows[ProjectSheetLine.Categories.Contains(l.Category) ? l.Category : "Other"].Estimated += l.Amount;
        foreach (var i in ApprovedChanges.SelectMany(c => c.Items)) rows[ProjectSheetLine.Categories.Contains(i.Category) ? i.Category : "Other"].Estimated += i.Cost;
        foreach (var o in Outs) rows[o.Category].Actual += o.Out;
        rows["Labor"].Actual += LaborCost;
        foreach (var po in Pos)
        {
            var ratio = po.Total != 0 ? po.Remaining / po.Total : 0;
            foreach (var it in po.Order.Items)
            {
                var cat = ProjectSheetLine.Categories.Contains(it.Category) ? it.Category : ProjectSheetLine.SheetCategory(it.Category);
                rows[cat].Committed += it.Amount * ratio;
            }
        }
        return rows.Values.ToList();
    }

    /// <summary>Forecast final cost = for each category, the larger of the estimate and (actual + committed).</summary>
    public static decimal ForecastCost(IEnumerable<SheetCompareRow> compare)
        => compare.Sum(r => Math.Max(r.Estimated, r.Actual + r.Committed));

    public List<VendorSpendRow> Vendors()
    {
        var v = new Dictionary<string, VendorSpendRow>(StringComparer.OrdinalIgnoreCase);
        VendorSpendRow Get(string k) { k = string.IsNullOrWhiteSpace(k) ? "(no name)" : k.Trim(); return v.TryGetValue(k, out var r) ? r : v[k] = new VendorSpendRow { Name = k }; }
        foreach (var po in Pos) { var r = Get(po.Order.Vendor?.Name ?? ""); r.Pos++; r.Ordered += po.Total; }
        foreach (var o in Outs.Where(o => !string.IsNullOrWhiteSpace(o.Party))) Get(o.Party).Paid += o.Out;
        return v.Values.OrderByDescending(r => r.Paid).ToList();
    }

    /// <summary>Ledger rows in date order with a running balance (labor optional).</summary>
    public List<CashRow> Ledger(bool includeLabor)
    {
        var order = new Dictionary<string, int> { ["in"] = 0, ["out"] = 1, ["labor"] = 2 };
        var rows = Ins.Concat(Outs).Concat(includeLabor ? Labor : Enumerable.Empty<CashRow>())
            .OrderBy(r => r.Date ?? DateTime.MaxValue).ThenBy(r => order[r.Kind]).ToList();
        decimal run = 0;
        foreach (var r in rows) { run += r.In - r.Out; r.Balance = run; }
        return rows;
    }

    /// <summary>Expected cash: unpaid invoice balances coming in, unpaid PO balances going out.</summary>
    public List<CashRow> Expected(decimal cashNow)
    {
        var rows = new List<CashRow>();
        foreach (var d in Invoices.Where(d => d.Balance > 0.005m))
            rows.Add(new CashRow { Date = d.EffectiveDue, Kind = "in", Type = "Invoice due", What = $"Invoice {d.Number}", Party = d.CustomerName, In = d.Balance });
        foreach (var p in Pos.Where(p => p.Remaining > 0.005m))
            rows.Add(new CashRow { Date = p.Order.DeliveryDate ?? p.Order.Date.AddDays(30), Kind = "out", Type = "Vendor balance due", What = $"PO PO:{p.Order.Number}", Party = p.Order.Vendor?.Name ?? "", Out = p.Remaining });
        rows = rows.OrderBy(r => r.Date).ThenBy(r => r.Kind == "in" ? 0 : 1).ToList();
        var run = cashNow;
        foreach (var r in rows) { run += r.In - r.Out; r.Balance = run; }
        return rows;
    }
}
