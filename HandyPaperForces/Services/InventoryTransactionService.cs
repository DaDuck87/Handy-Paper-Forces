using System;
using HandyPaperForces.Data;
using HandyPaperForces.Models;

namespace HandyPaperForces.Services;

public static class InventoryTransactionService
{
    /// <summary>
    /// Posts a stock-change transaction for a Part or a HousePart (exactly one of the two
    /// ids should be supplied) and updates that item's QuantityOnHand to match. This is the
    /// single place stock quantities change, so the transaction log always stays in sync.
    /// </summary>
    public static void Post(int? partId, int? housePartId, string type, decimal quantityChange, string reference, string notes)
    {
        if (partId == null && housePartId == null)
            throw new ArgumentException("A transaction must reference either a Part or a HousePart.");

        using var db = new AppDbContext();

        if (partId is int pid)
        {
            var part = db.Parts.Find(pid);
            if (part == null) return;
            part.QuantityOnHand += quantityChange;
        }
        else if (housePartId is int hid)
        {
            var housePart = db.HouseParts.Find(hid);
            if (housePart == null) return;
            housePart.QuantityOnHand += quantityChange;
        }

        db.InventoryTransactions.Add(new InventoryTransaction
        {
            Date = DateTime.Today,
            PartId = partId,
            HousePartId = housePartId,
            Type = type,
            QuantityChange = quantityChange,
            Reference = reference,
            Notes = notes
        });

        db.SaveChanges();
    }
}
