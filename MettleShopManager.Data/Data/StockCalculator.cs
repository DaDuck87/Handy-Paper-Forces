using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Data;

/// <summary>Stock position of one part or house part.</summary>
public class StockItem
{
    public bool IsHouse { get; init; }
    public int Id { get; init; }
    public string Key => (IsHouse ? "H" : "P") + Id;
    public string Number { get; init; } = "";
    public string Name { get; init; } = "";
    public string Unit { get; init; } = "ea";
    public string Revision { get; init; } = "";
    public string TypeLabel => IsHouse ? "House" : PartType;
    public string PartType { get; init; } = "Buy";
    public bool Active { get; init; } = true;
    public decimal OnHand { get; set; }
    public Dictionary<string, decimal> Locations { get; } = new(StringComparer.OrdinalIgnoreCase);
    public decimal Allocated { get; set; }
    /// <summary>Still owed on open backorders (an issue that ran out of stock).</summary>
    public decimal Backordered { get; set; }
    public decimal OnOrder { get; set; }
    public decimal Available => OnHand - Allocated - Backordered;
    public decimal StdCost { get; set; }
    public decimal AvgCost { get; set; }
    public decimal Value => OnHand * AvgCost;
    public decimal ReorderPoint { get; init; }
    public decimal ReorderQuantity { get; init; }
    public decimal SafetyStock { get; init; }
    public int? VendorId { get; init; }
    public string VendorName { get; init; } = "";
    public int LeadDays { get; init; }

    public string LocationsText => Locations.Count == 0 ? "—"
        : string.Join(" · ", Locations.Where(l => l.Value != 0).OrderBy(l => l.Key).Select(l => $"{l.Key} {l.Value:0.###}"));
    public string Label => string.IsNullOrWhiteSpace(Number) ? Name : $"{Number} - {Name}";

    /// <summary>Old app's reorder rule: when available + on order drops below the reorder point,
    /// order enough to get back to reorder point + safety stock (or the reorder quantity if bigger).</summary>
    public decimal SuggestedQty
    {
        get
        {
            var have = Available + OnOrder;
            // Short for jobs (reserved more than there is): order at least what's missing.
            if (ReorderPoint <= 0) return have < 0 ? Math.Ceiling(-have) : 0;
            if (have >= ReorderPoint) return 0;
            var q = Math.Ceiling(ReorderPoint + SafetyStock - have);
            return Math.Max(q, ReorderQuantity);
        }
    }
    public bool IsShort => Available < 0;
    public override string ToString() => Label;
}

public class ExplodeRow
{
    public int Level { get; init; }
    public bool IsHouse { get; init; }
    public int Id { get; init; }
    public string Label { get; init; } = "";
    public string Reference { get; init; } = "";
    public decimal Need { get; init; }
    public bool IsSubAssembly { get; init; }
    public string Indent => new string(' ', Level * 4) + Label;
}

public class ShortageRow
{
    public StockItem Item { get; init; } = null!;
    public decimal Need { get; init; }
    public decimal Available => Item.Available;
    public decimal Short => Math.Max(0, Need - Item.Available);
    public string Label => Item.Label;
}

/// <summary>
/// Stock figures worked out the old app's way: on hand by location from the transaction log
/// (anything not explained by a transaction is counted at MAIN), allocated = open reservations,
/// on order = open purchase orders not yet received (and open "make" work orders for house parts),
/// average cost from receipts (falls back to the standard cost).
/// </summary>
public class StockCalculator
{
    public Dictionary<string, StockItem> Items { get; } = new();
    private readonly Dictionary<int, HousePart> _house;
    private readonly Dictionary<int, Part> _parts;

    public StockCalculator(AppDbContext db)
    {
        _parts = db.Parts.Include(p => p.Vendor).ToList().ToDictionary(p => p.Id);
        _house = db.HouseParts.Include(h => h.BomItems).ToList().ToDictionary(h => h.Id);

        foreach (var p in _parts.Values)
            Items["P" + p.Id] = new StockItem
            {
                Id = p.Id, Number = p.PartNumber, Name = p.Name, Unit = p.Unit, Revision = p.Revision, PartType = p.PartType, Active = p.Active,
                OnHand = p.QuantityOnHand, StdCost = p.UnitCost, ReorderPoint = p.ReorderPoint, ReorderQuantity = p.ReorderQuantity,
                SafetyStock = p.SafetyStock, VendorId = p.VendorId, VendorName = p.Vendor?.Name ?? "", LeadDays = p.LeadDays,
            };
        foreach (var h in _house.Values)
            Items["H" + h.Id] = new StockItem
            {
                IsHouse = true, Id = h.Id, Number = h.PartNumber, Name = h.Name, Unit = h.Unit, Revision = h.Revision, Active = h.Active,
                OnHand = h.QuantityOnHand, ReorderPoint = h.ReorderPoint, ReorderQuantity = h.ReorderQuantity, SafetyStock = h.SafetyStock,
                LeadDays = h.LeadDays,
            };
        foreach (var h in _house.Values) Items["H" + h.Id].StdCost = RollCost(h.Id);

        var rq = new Dictionary<string, (decimal q, decimal c)>();
        foreach (var t in db.InventoryTransactions.ToList())
        {
            var key = t.PartId is int pid ? "P" + pid : t.HousePartId is int hid ? "H" + hid : null;
            if (key == null || !Items.TryGetValue(key, out var s)) continue;
            var loc = string.IsNullOrWhiteSpace(t.Location) ? "MAIN" : t.Location.Trim().ToUpperInvariant();
            s.Locations[loc] = (s.Locations.TryGetValue(loc, out var v) ? v : 0) + t.QuantityChange;
            if ((t.Type == "Receipt" || t.Type == "Receive") && t.QuantityChange > 0 && t.UnitCost > 0)
            {
                rq.TryGetValue(key, out var a);
                rq[key] = (a.q + t.QuantityChange, a.c + t.QuantityChange * t.UnitCost);
            }
        }
        foreach (var s in Items.Values)
        {
            var diff = s.OnHand - s.Locations.Values.Sum();
            if (Math.Abs(diff) > 0.0000001m) s.Locations["MAIN"] = (s.Locations.TryGetValue("MAIN", out var m) ? m : 0) + diff;
            foreach (var k in s.Locations.Where(l => l.Value == 0).Select(l => l.Key).ToList()) s.Locations.Remove(k);
            s.AvgCost = rq.TryGetValue(s.Key, out var a) && a.q > 0 ? a.c / a.q : s.StdCost;
        }

        foreach (var r in db.PartReservations.Where(r => r.Status == "Open").ToList())
            if (Items.TryGetValue("P" + r.PartId, out var s)) s.Allocated += r.Qty;

        foreach (var b in db.Backorders.Where(b => b.Status == "Open").ToList())
        {
            var bk = b.PartId is int bp ? "P" + bp : b.HousePartId is int bh ? "H" + bh : null;
            if (bk != null && Items.TryGetValue(bk, out var s)) s.Backordered += b.Qty;
        }

        foreach (var o in db.PurchaseOrders.Include(o => o.Items).ToList().Where(o => o.IsOpen))
            foreach (var it in o.Items.Where(i => i.PartId != null))
                if (Items.TryGetValue("P" + it.PartId, out var s)) s.OnOrder += it.QtyRemaining;

        foreach (var w in db.WorkOrders.Where(w => w.MakeHousePartId != null && !w.MakeReceived).ToList()
                     .Where(w => w.Status != "Completed" && w.Status != "Cancelled"))
            if (Items.TryGetValue("H" + w.MakeHousePartId, out var s)) s.OnOrder += w.MakeQty;
    }

    public StockItem? Get(int? partId, int? housePartId)
        => partId is int p && Items.TryGetValue("P" + p, out var a) ? a
         : housePartId is int h && Items.TryGetValue("H" + h, out var b) ? b : null;

    /// <summary>Cost to make one house part: BOM quantities (with scrap) x component cost, rolled up through sub-assemblies.</summary>
    public decimal RollCost(int housePartId, HashSet<int>? seen = null)
    {
        if (!_house.TryGetValue(housePartId, out var h)) return 0;
        seen ??= new HashSet<int>();
        if (!seen.Add(housePartId)) return 0;
        decimal total = 0;
        foreach (var b in h.BomItems)
        {
            if (b.ComponentPartId is int pid && _parts.TryGetValue(pid, out var p)) total += b.QuantityWithScrap * p.UnitCost;
            else if (b.ComponentHousePartId is int hid) total += b.QuantityWithScrap * RollCost(hid, new HashSet<int>(seen));
        }
        return total;
    }

    /// <summary>Multi-level BOM explosion for building <paramref name="qty"/> of a house part.</summary>
    public List<ExplodeRow> Explode(int housePartId, decimal qty, int level = 0, HashSet<int>? seen = null, List<ExplodeRow>? output = null)
    {
        output ??= new List<ExplodeRow>();
        seen ??= new HashSet<int>();
        if (!_house.TryGetValue(housePartId, out var h) || !seen.Add(housePartId)) return output;
        foreach (var b in h.BomItems)
        {
            var need = qty * b.QuantityWithScrap;
            if (b.ComponentPartId is int pid && _parts.TryGetValue(pid, out var p))
                output.Add(new ExplodeRow { Level = level + 1, Id = p.Id, Label = p.ToString(), Reference = b.Reference, Need = need });
            else if (b.ComponentHousePartId is int hid && _house.TryGetValue(hid, out var sub))
            {
                var hasBom = sub.BomItems.Count > 0;
                output.Add(new ExplodeRow { Level = level + 1, IsHouse = true, Id = sub.Id, Label = sub.ToString(), Reference = b.Reference, Need = need, IsSubAssembly = hasBom });
                if (hasBom) Explode(hid, need, level + 1, new HashSet<int>(seen), output);
            }
        }
        return output;
    }

    /// <summary>What has to be on hand to build: leaf items (parts, and house parts with no BOM) totalled, vs available.</summary>
    public List<ShortageRow> Needs(int housePartId, decimal qty)
        => Explode(housePartId, qty).Where(r => !r.IsSubAssembly)
            .GroupBy(r => (r.IsHouse ? "H" : "P") + r.Id)
            .Where(g => Items.ContainsKey(g.Key))
            .Select(g => new ShortageRow { Item = Items[g.Key], Need = g.Sum(r => r.Need) })
            .OrderBy(r => r.Label).ToList();

    /// <summary>House parts whose BOM uses the given part or house part.</summary>
    public List<string> WhereUsed(int? partId, int? housePartId)
        => _house.Values.Where(h => h.BomItems.Any(b => (partId != null && b.ComponentPartId == partId) || (housePartId != null && b.ComponentHousePartId == housePartId)))
            .Select(h => h.ToString()).OrderBy(x => x).ToList();
}
