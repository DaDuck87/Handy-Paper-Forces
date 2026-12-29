using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Data;

/// <summary>One thing the contract pays for: a stage, an approved change order, or the rest of the contract.</summary>
public class BillingRow
{
    /// <summary>"S12" = stage 12, "C3" = change order 3, "R" = the rest of the contract.</summary>
    public string Key { get; set; } = ProjectBilling.RestKey;
    public string Label { get; set; } = "";
    public decimal Value { get; set; }
    /// <summary>Invoiced so far, before sales tax and before anything held back.</summary>
    public decimal Billed { get; set; }
    public decimal Left => Value - Billed;
}

/// <summary>What the customer owes on one invoice's stages at the time it was made; printed under the invoice.</summary>
public class BillingSnapshot
{
    public decimal Original { get; set; }
    public decimal Changes { get; set; }
    public decimal HeldBefore { get; set; }
    public List<BillingRow> Rows { get; set; } = new();

    public static BillingSnapshot? Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<BillingSnapshot>(json); } catch { return null; }
    }
}

/// <summary>
/// A project's contract and what has been billed of it. The invoices themselves are the record: each line
/// says which stage or change order it bills, so editing or deleting an invoice is counted right away.
/// Contract = contract value + approved change orders, before sales tax. Project invoice lines that aren't tied to a stage
/// or change order count against the rest of the contract. Retainage lines (money held back) are kept apart: they
/// change what the customer pays now, not how much of the contract is billed.
/// </summary>
public class ProjectBilling
{
    public const string RestKey = "R";
    public static string StageKey(int id) => "S" + id;
    public static string ChangeKey(int id) => "C" + id;

    public decimal Original { get; private set; }
    /// <summary>Approved change orders.</summary>
    public decimal Changes { get; private set; }
    /// <summary>Change orders the customer hasn't answered yet.</summary>
    public decimal Pending { get; private set; }
    public decimal Contract => Original + Changes;
    public decimal Billed { get; private set; }
    public decimal Left => Contract - Billed;
    /// <summary>Retainage held back so far and not yet billed.</summary>
    public decimal Held { get; private set; }
    public List<BillingRow> Rows { get; } = new();
    public List<ChangeOrder> ChangeOrders { get; } = new();

    public static ProjectBilling Build(AppDbContext db, int projectId)
    {
        var p = db.Projects.AsNoTracking().Include(x => x.BillingLines).First(x => x.Id == projectId);
        var b = new ProjectBilling { Original = p.ContractValue };
        b.ChangeOrders.AddRange(db.ChangeOrders.AsNoTracking().Include(c => c.Items).Where(c => c.ProjectId == projectId).ToList().OrderBy(c => c.Number));
        var approved = b.ChangeOrders.Where(c => c.IsApproved).ToList();
        b.Changes = approved.Sum(c => c.Price);
        b.Pending = b.ChangeOrders.Where(c => c.IsPending).Sum(c => c.Price);

        var stages = p.BillingLines.OrderBy(l => l.SortOrder).ThenBy(l => l.Id).ToList();
        foreach (var l in stages) b.Rows.Add(new BillingRow { Key = StageKey(l.Id), Label = l.Description, Value = l.Amount });
        var rest = new BillingRow { Label = stages.Count == 0 ? "Contract" : "Rest of the contract", Value = p.ContractValue - stages.Sum(l => l.Amount) };
        b.Rows.Add(rest);
        foreach (var c in approved) b.Rows.Add(new BillingRow { Key = ChangeKey(c.Id), Label = $"{c.NumberLabel} {c.Title}".Trim(), Value = c.Price });

        var byKey = b.Rows.ToDictionary(r => r.Key);
        foreach (var it in db.Documents.AsNoTracking().Include(d => d.Items).Where(d => d.Type == DocType.Invoice && d.ProjectId == projectId).ToList().SelectMany(d => d.Items))
        {
            if (it.IsRetainage) { b.Held -= it.Amount; continue; }
            b.Billed += it.Amount;
            (byKey.TryGetValue(KeyOf(it), out var row) ? row : rest).Billed += it.Amount;
        }
        // Nothing outside the stages and nothing billed there: no need for the line.
        if (rest.Value == 0 && rest.Billed == 0) b.Rows.Remove(rest);
        return b;
    }

    public static string KeyOf(DocItem it) => it.BillingLineId is int s ? StageKey(s) : it.ChangeOrderId is int c ? ChangeKey(c) : RestKey;

    public bool HasStages => Rows.Any(r => r.Key[0] == 'S');

    /// <summary>What's left on every line, for "bill everything left". Lines billed past their value are left alone.</summary>
    public Dictionary<string, decimal> EverythingLeft() =>
        Rows.Where(r => Math.Abs(r.Left) > 0.004m && Math.Sign(r.Left) == Math.Sign(r.Value)).ToDictionary(r => r.Key, r => r.Left);

    /// <summary>Puts one bill on an invoice that isn't saved yet: a line for each amount, then the retainage.
    /// <paramref name="release"/> bills the money held back so far and holds nothing back from this one.</summary>
    public void Fill(Document invoice, IReadOnlyDictionary<string, decimal> amounts, decimal retainagePct, bool release)
    {
        decimal work = 0;
        foreach (var r in Rows)
        {
            if (!amounts.TryGetValue(r.Key, out var raw)) continue;
            var amount = Round(raw);
            if (amount == 0) continue;
            work += amount;
            var id = r.Key.Length > 1 ? int.Parse(r.Key[1..]) : (int?)null;
            invoice.Items.Add(new DocItem
            {
                Category = "Labor / Service", Description = LineText(r, amount), Qty = 1, Rate = amount,
                BillingLineId = r.Key[0] == 'S' ? id : null, ChangeOrderId = r.Key[0] == 'C' ? id : null,
            });
        }
        if (release)
        {
            if (Held != 0) invoice.Items.Add(new DocItem { Category = "Retainage", Description = "Retainage now due", Qty = 1, Rate = Round(Held), IsRetainage = true });
        }
        else if (Round(work * retainagePct / 100m) is var held && held != 0)
            invoice.Items.Add(new DocItem { Category = "Retainage", Description = $"Retainage held back ({retainagePct:0.##}%)", Qty = 1, Rate = -held, IsRetainage = true });

        invoice.BillingSnapshot = JsonSerializer.Serialize(new BillingSnapshot { Original = Original, Changes = Changes, HeldBefore = Held, Rows = Rows });
    }

    private static string LineText(BillingRow r, decimal amount)
    {
        var after = r.Billed + amount;
        if (r.Value == 0) return r.Label;
        if (r.Billed == 0 && Math.Abs(after - r.Value) < 0.005m) return r.Label;
        var text = $"{r.Label} - {after / r.Value * 100:0.##}% of {r.Value:C}";
        return r.Billed == 0 ? text : text + $", less {r.Billed:C} billed before";
    }

    /// <summary>Same sales tax as the project's latest invoice, or the estimate it came from.</summary>
    public static void CopyTax(AppDbContext db, Document invoice)
    {
        var from = db.Documents.AsNoTracking().Where(d => d.ProjectId == invoice.ProjectId).ToList()
            .OrderBy(d => d.Type == DocType.Invoice ? 0 : 1).ThenByDescending(d => d.Id).FirstOrDefault();
        if (from == null) return;
        invoice.TaxOption = from.TaxOption;
        invoice.TaxRate = from.TaxRate;
    }

    public static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
