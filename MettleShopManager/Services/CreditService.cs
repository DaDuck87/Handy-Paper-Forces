using System;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

/// <summary>
/// Client credit from overpayments. An overpayment stays recorded on the invoice it was paid
/// against (that is what actually happened); the extra becomes credit the client can use on other
/// invoices, recorded there as a payment with the method "Client credit".
/// </summary>
public static class CreditService
{
    public const string Method = "Client credit";

    /// <summary>Credit available to the client, not counting invoice <paramref name="excludeDocId"/>.
    /// The client is matched by ClientId, or by customer name for invoices without one.</summary>
    public static decimal Available(int? clientId, string customerName, int? excludeDocId)
    {
        if (clientId == null && string.IsNullOrWhiteSpace(customerName)) return 0;
        using var db = new AppDbContext();
        var name = (customerName ?? "").Trim().ToLower();
        var docs = db.Documents.Include(d => d.Items).Include(d => d.Payments)
            .Where(d => d.Type == DocType.Invoice && (excludeDocId == null || d.Id != excludeDocId))
            .Where(d => clientId != null ? d.ClientId == clientId : d.CustomerName.ToLower() == name)
            .ToList();
        var over = docs.Sum(d => Math.Max(0, d.AmountPaid - d.Total));
        var used = docs.Sum(d => d.Payments.Where(p => p.Method == Method).Sum(p => p.Amount));
        return Math.Max(0, Math.Round(over - used, 2, System.MidpointRounding.AwayFromZero));
    }
}
