using System;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.Services;

public static class PurchaseOrderService
{
    /// <summary>
    /// Finds every Part below its reorder point, groups the shortages by preferred vendor,
    /// and creates one draft Purchase Order per vendor with a line for each shortage part
    /// (suggested quantity = the part's ReorderQuantity, or enough to reach the reorder
    /// point if no reorder quantity was set). Parts with no vendor assigned are skipped --
    /// there's nowhere to put them without one.
    /// Returns the number of purchase orders created.
    /// </summary>
    public static int CreateDraftPOsFromShortages()
    {
        using var db = new AppDbContext();

        var shortages = db.Parts
            .Where(p => p.VendorId != null && p.QuantityOnHand < p.ReorderPoint)
            .ToList();

        if (shortages.Count == 0) return 0;

        var maxNumber = db.PurchaseOrders.Select(po => (int?)po.Number).Max() ?? 4999;
        int created = 0;

        foreach (var group in shortages.GroupBy(p => p.VendorId))
        {
            maxNumber++;
            var po = new PurchaseOrder
            {
                Number = maxNumber,
                Date = DateTime.Today,
                VendorId = group.Key,
                Status = "Draft",
                Notes = "Auto-drafted from reorder suggestions."
            };

            foreach (var part in group)
            {
                var suggestedQty = part.ReorderQuantity > 0
                    ? part.ReorderQuantity
                    : Math.Max(1, part.ReorderPoint - part.QuantityOnHand);

                po.Items.Add(new PurchaseOrderItem
                {
                    PartId = part.Id,
                    Description = $"{part.PartNumber} - {part.Name}",
                    Qty = suggestedQty,
                    UnitCost = part.UnitCost
                });
            }

            db.PurchaseOrders.Add(po);
            created++;
        }

        db.SaveChanges();
        return created;
    }
}
