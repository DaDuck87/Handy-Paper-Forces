using System;
using System.Collections.Generic;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;

namespace HandyPaperForces.Services;

public static class PurchaseOrderService
{
    /// <summary>Reorder suggestions from the stock figures (available + on order below the reorder point).</summary>
    public static List<(StockItem Item, decimal Qty)> Suggestions()
    {
        using var db = new AppDbContext();
        var s = new StockCalculator(db);
        return s.Items.Values.Where(i => i.Active && i.SuggestedQty > 0).Select(i => (i, i.SuggestedQty)).ToList();
    }

    /// <summary>
    /// Old app's poFromShortages: bought parts become one draft purchase order per preferred vendor
    /// (parts with no vendor go on a PO with no vendor picked); house parts become "make" work orders.
    /// Returns a message saying what was created.
    /// </summary>
    public static string CreateFromShortages(IEnumerable<(StockItem Item, decimal Qty)> items, string note = "Created from inventory shortages / reorder suggestions")
    {
        var list = items.Where(i => i.Qty > 0).ToList();
        if (list.Count == 0) return "Nothing needs ordering right now.";
        using var db = new AppDbContext();
        var msgs = new List<string>();

        var buy = list.Where(i => !i.Item.IsHouse).ToList();
        if (buy.Count > 0)
        {
            var poUsed = db.PurchaseOrders.Select(po => po.Number).ToHashSet();
            var made = new List<int>();
            foreach (var g in buy.GroupBy(i => i.Item.VendorId))
            {
                var poNum = DocNumbers.Next(poUsed); poUsed.Add(poNum);
                var po = new PurchaseOrder { Number = poNum, Date = DateTime.Today, VendorId = g.Key, Status = "Draft", Notes = note };
                var lead = g.Max(i => i.Item.LeadDays);
                if (lead > 0) po.DeliveryDate = DateTime.Today.AddDays(lead);
                foreach (var (item, qty) in g)
                    po.Items.Add(new PurchaseOrderItem { PartId = item.Id, Category = "Materials", Description = item.Label, Qty = qty, UnitCost = item.StdCost });
                db.PurchaseOrders.Add(po);
                made.Add(po.Number);
            }
            msgs.Add($"{made.Count} draft purchase order{(made.Count == 1 ? "" : "s")} (#{string.Join(", #", made)})");
        }

        var make = list.Where(i => i.Item.IsHouse).ToList();
        if (make.Count > 0)
        {
            var made = new List<int>();
            foreach (var (item, qty) in make)
            {
                var wo = MakeWorkOrder(db, item.Id, qty);
                made.Add(wo.Number);
            }
            msgs.Add($"{made.Count} work order{(made.Count == 1 ? "" : "s")} to make parts in-house (#{string.Join(", #", made)})");
        }
        db.SaveChanges();
        return "Created " + string.Join(" and ", msgs) + ". Purchase orders are under Purchase Orders; work orders are under Work Orders.";
    }

    /// <summary>Old app's makeWO: an in-house work order that makes a house part (completing it adds them to stock).</summary>
    public static WorkOrder MakeWorkOrder(AppDbContext db, int housePartId, decimal qty, DateTime? due = null)
    {
        var hp = db.HouseParts.Find(housePartId)!;
        var bom = db.BomItems.Where(b => b.HousePartId == housePartId).ToList();
        var parts = db.Parts.ToDictionary(p => p.Id);
        var houses = db.HouseParts.ToDictionary(h => h.Id);
        var mats = string.Join(Environment.NewLine, bom.Select(b =>
        {
            var name = b.ComponentPartId is int p && parts.TryGetValue(p, out var pp) ? pp.ToString()
                : b.ComponentHousePartId is int h && houses.TryGetValue(h, out var hh) ? hh.ToString() : "(part)";
            return $"{qty * b.QuantityWithScrap:0.###} x {name}";
        }));
        var number = DocNumbers.Next(db.WorkOrders.Select(w => w.Number).ToList()
            .Concat(db.ChangeTracker.Entries<WorkOrder>().Select(e => e.Entity.Number)).ToHashSet());
        var wo = new WorkOrder
        {
            Number = number, Date = DateTime.Today, Job = $"Make {qty:0.##} x {hp.PartNumber}",
            Description = $"Make {qty:0.##} x {hp}", ScheduledDate = due, Status = due != null ? "Scheduled" : "New",
            Materials = mats, MakeHousePartId = hp.Id, MakeQty = qty,
            Notes = "In-house production. Completing this work order adds the finished parts to stock.",
        };
        wo.Tasks.Add(new WorkOrderTask { Text = $"Make {qty:0.##} x {hp.PartNumber}" });
        db.WorkOrders.Add(wo);
        return wo;
    }
}
