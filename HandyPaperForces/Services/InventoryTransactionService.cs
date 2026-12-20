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
    public static void Post(int? partId, int? housePartId, string type, decimal quantityChange, string reference, string notes,
        string location = "MAIN", decimal unitCost = 0, int? purchaseOrderId = null)
    {
        if (partId == null && housePartId == null)
            throw new ArgumentException("A transaction must reference either a Part or a HousePart.");

        using var db = new AppDbContext();
        if (!Apply(db, partId, housePartId, quantityChange)) return;
        db.InventoryTransactions.Add(Make(partId, housePartId, type, quantityChange, reference, notes, location, unitCost, purchaseOrderId));
        db.SaveChanges();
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
