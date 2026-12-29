using System;
using System.Linq;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Data;

/// <summary>The steps of a change order that move money: recording the customer's answer, taking it back, deleting.
/// Each returns what's wrong in plain words, or null when done.</summary>
public static class ChangeOrderRules
{
    public static string? Approve(int id, string by, DateTime date, string method, string reference, string recordedBy, byte[]? signature = null)
    {
        if (string.IsNullOrWhiteSpace(by)) return "Enter who approved it for the customer.";
        using var db = new AppDbContext();
        var c = db.ChangeOrders.Include(x => x.Items).FirstOrDefault(x => x.Id == id);
        if (c == null) return "This change order has been deleted.";
        if (c.IsApproved) return "This change order is already approved.";
        if (c.Items.Count == 0) return "Add at least one line first (use a price of 0 for a change that costs nothing).";
        c.Status = ChangeOrder.Approved;
        c.ApprovedBy = by.Trim(); c.ApprovedAt = date.Date; c.ApprovalMethod = method; c.ApprovalReference = reference.Trim();
        c.RecordedBy = recordedBy;
        c.SignatureImage = signature;
        db.SaveChanges();
        return null;
    }

    public static string? Decline(int id, string recordedBy)
    {
        using var db = new AppDbContext();
        var c = db.ChangeOrders.Find(id);
        if (c == null) return "This change order has been deleted.";
        if (c.IsApproved) return "This change order is approved. Undo the approval first.";
        c.Status = ChangeOrder.Declined;
        c.RecordedBy = recordedBy;
        db.SaveChanges();
        return null;
    }

    /// <summary>Back to Draft: takes an approved change order out of the contract again.</summary>
    public static string? Reopen(int id)
    {
        using var db = new AppDbContext();
        var c = db.ChangeOrders.Find(id);
        if (c == null) return "This change order has been deleted.";
        if (InvoiceNumbers(db, id) is { Length: > 0 } on)
            return $"It's already billed on invoice {on}. Remove its line there first, or make a new change order for the difference.";
        c.Status = ChangeOrder.Draft;
        c.ApprovedBy = c.ApprovalMethod = c.ApprovalReference = c.RecordedBy = "";
        c.ApprovedAt = null;
        c.SignatureImage = null;
        db.SaveChanges();
        return null;
    }

    public static string? Delete(int id)
    {
        using var db = new AppDbContext();
        var c = db.ChangeOrders.Find(id);
        if (c == null) return null;
        if (c.IsApproved) return $"{c.NumberLabel} is approved and part of the contract. Open it and undo the approval first.";
        db.ChangeOrders.Remove(c);
        db.SaveChanges();
        return null;
    }

    private static string InvoiceNumbers(AppDbContext db, int id) =>
        string.Join(", ", db.DocItems.Where(i => i.ChangeOrderId == id).Select(i => i.Document!.Number).Distinct().ToList());
}
