using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.Services;

public static class InventoryTransactionService
{
    /// <summary>
    /// Posts a stock-change transaction for a Part or a HousePart (exactly one of the two
    /// ids should be supplied) and updates that item's QuantityOnHand to match. This is the
    /// single place stock quantities change, so the transaction log always stays in sync.
    /// A receipt also fills the item's open backorders, oldest first; the returned text says
    /// what was filled (null when nothing was).
    /// </summary>
    public static string? Post(int? partId, int? housePartId, string type, decimal quantityChange, string reference, string notes,
        string location = "MAIN", decimal unitCost = 0, int? purchaseOrderId = null)
    {
        if (partId == null && housePartId == null)
            throw new ArgumentException("A transaction must reference either a Part or a HousePart.");

        using var db = new AppDbContext();
        if (!Apply(db, partId, housePartId, quantityChange)) return null;
        db.InventoryTransactions.Add(Make(partId, housePartId, type, quantityChange, reference, notes, location, unitCost, purchaseOrderId));
        string? note = null;
        if (quantityChange > 0 && (type == "Receipt" || type == "Return"))
            note = FillBackorders(db, partId, housePartId, quantityChange, location);
        db.SaveChanges();
        return note;
    }

    /// <summary>
    /// Uses or ships <paramref name="qty"/>: whatever is on hand goes out now (from <paramref name="location"/>,
    /// or, when it is null, from every location, largest first) and the rest is put on backorder.
    /// One save: both happen or neither does.
    /// </summary>
    public static (decimal Issued, decimal Backordered) IssueOrBackorder(int? partId, int? housePartId, decimal qty, string? location,
        string reference, string notes)
    {
        if (qty <= 0) return (0, 0);
        using var db = new AppDbContext();
        var calc = new StockCalculator(db);
        var item = calc.Get(partId, housePartId);
        if (item == null) return (0, 0);

        var sources = location == null
            ? item.Locations.Where(l => l.Value > 0).OrderByDescending(l => l.Value).Select(l => (l.Key, l.Value)).ToList()
            : new List<(string, decimal)> { (location.Trim().ToUpperInvariant(), item.Locations.TryGetValue(location.Trim(), out var h) ? h : 0) };

        decimal left = qty, issued = 0;
        foreach (var (loc, have) in sources)
        {
            if (left <= 0.000000001m || have <= 0) continue;
            var take = Math.Min(have, left);
            Apply(db, partId, housePartId, -take);
            db.InventoryTransactions.Add(Make(partId, housePartId, "Issue", -take, reference, notes, loc, 0, null));
            left -= take;
            issued += take;
        }
        if (left > 0.000000001m)
        {
            db.Backorders.Add(new Backorder
            {
                PartId = partId, HousePartId = housePartId, Qty = left, OriginalQty = left,
                Location = sources.FirstOrDefault().Item1 ?? "MAIN", Reference = reference, Notes = notes,
                User = CurrentSession.CurrentUser?.Username ?? "",
            });
        }
        db.SaveChanges();
        return (issued, Math.Max(0, left));
    }

    /// <summary>Issues whatever is on hand now against one open backorder. Returns the quantity filled.</summary>
    public static decimal FillFromStock(int backorderId)
    {
        using var db = new AppDbContext();
        var bo = db.Backorders.Find(backorderId);
        if (bo == null || !bo.IsOpen) return 0;
        var item = new StockCalculator(db).Get(bo.PartId, bo.HousePartId);
        if (item == null) return 0;
        decimal filled = 0;
        foreach (var (loc, have) in item.Locations.Where(l => l.Value > 0).OrderByDescending(l => l.Value).ToList())
        {
            if (bo.Qty <= 0.000000001m) break;
            var take = Math.Min(have, bo.Qty);
            Apply(db, bo.PartId, bo.HousePartId, -take);
            db.InventoryTransactions.Add(Make(bo.PartId, bo.HousePartId, "Issue", -take, bo.Reference, "Backorder filled", loc, 0, null));
            bo.Qty -= take;
            filled += take;
        }
        if (bo.Qty <= 0.000000001m) { bo.Qty = 0; bo.Status = "Filled"; bo.ClosedDate = DateTime.Today; }
        db.SaveChanges();
        return filled;
    }

    public static void CancelBackorder(int backorderId)
    {
        using var db = new AppDbContext();
        var bo = db.Backorders.Find(backorderId);
        if (bo == null || !bo.IsOpen) return;
        bo.Status = "Cancelled";
        bo.ClosedDate = DateTime.Today;
        db.SaveChanges();
    }

    // Stock that just came in goes to the oldest open backorders first.
    private static string? FillBackorders(AppDbContext db, int? partId, int? housePartId, decimal received, string location)
    {
        var open = db.Backorders.Where(b => b.Status == "Open" && b.PartId == partId && b.HousePartId == housePartId)
            .OrderBy(b => b.Date).ThenBy(b => b.Id).ToList();
        if (open.Count == 0) return null;
        var loc = string.IsNullOrWhiteSpace(location) ? "MAIN" : location.Trim().ToUpperInvariant();
        var lines = new List<string>();
        var left = received;
        foreach (var bo in open)
        {
            if (left <= 0.000000001m) break;
            var take = Math.Min(left, bo.Qty);
            Apply(db, partId, housePartId, -take);
            db.InventoryTransactions.Add(Make(partId, housePartId, "Issue", -take, bo.Reference, "Backorder filled", loc, 0, null));
            bo.Qty -= take;
            left -= take;
            if (bo.Qty <= 0.000000001m) { bo.Qty = 0; bo.Status = "Filled"; bo.ClosedDate = DateTime.Today; }
            lines.Add($"{take:0.###} went to backorder {bo.Reference}".Trim() + (bo.Status == "Filled" ? " (filled)" : $" ({bo.Qty:0.###} still owed)"));
        }
        return lines.Count == 0 ? null : string.Join("\n", lines);
    }

    /// <summary>Moves stock between locations: two transactions, on-hand total unchanged.</summary>
    public static void Transfer(int? partId, int? housePartId, decimal qty, string from, string to, string reference, string notes)
    {
        using var db = new AppDbContext();
        db.InventoryTransactions.Add(Make(partId, housePartId, "Transfer", -qty, reference, notes, from, 0, null));
        db.InventoryTransactions.Add(Make(partId, housePartId, "Transfer", qty, reference, notes, to, 0, null));
        db.SaveChanges();
    }

    private static bool Apply(AppDbContext db, int? partId, int? housePartId, decimal change)
    {
        if (partId is int pid)
        {
            var part = db.Parts.Find(pid);
            if (part == null) return false;
            part.QuantityOnHand += change;
        }
        else if (housePartId is int hid)
        {
            var housePart = db.HouseParts.Find(hid);
            if (housePart == null) return false;
            housePart.QuantityOnHand += change;
        }
        return true;
    }

    private static InventoryTransaction Make(int? partId, int? housePartId, string type, decimal change, string reference, string notes,
        string location, decimal unitCost, int? poId) => new()
    {
        Date = DateTime.Today,
        PartId = partId,
        HousePartId = housePartId,
        Type = type,
        QuantityChange = change,
        Reference = reference,
        Notes = notes,
        Location = string.IsNullOrWhiteSpace(location) ? "MAIN" : location.Trim().ToUpperInvariant(),
        UnitCost = unitCost,
        PurchaseOrderId = poId,
        User = CurrentSession.CurrentUser?.Username ?? "",
    };
}
