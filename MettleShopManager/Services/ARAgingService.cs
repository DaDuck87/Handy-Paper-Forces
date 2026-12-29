using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

/// <summary>Accounts receivable aging: every invoice with a balance, by days past its due date
/// (an invoice with no due date is due 30 days after its date).</summary>
public static class ARAgingService
{
    public static readonly string[] Labels = { "Current", "1-30 days", "31-60 days", "61-90 days", "90+ days" };

    public static string BucketFor(int daysOverdue) =>
        daysOverdue <= 0 ? "Current" :
        daysOverdue <= 30 ? "1-30 days" :
        daysOverdue <= 60 ? "31-60 days" :
        daysOverdue <= 90 ? "61-90 days" : "90+ days";

    public static (List<AROverdueRow> Rows, List<ARAgingBucket> Buckets) Build(DateTime today)
    {
        using var db = new AppDbContext();
        var open = db.Documents.Include(d => d.Items).Include(d => d.Payments)
            .Where(d => d.Type == DocType.Invoice).AsEnumerable()
            .Where(d => d.Balance > 0).OrderBy(d => d.EffectiveDue).ToList();
        var rows = open.Select(d =>
        {
            var days = (int)(today.Date - d.EffectiveDue.Date).TotalDays;
            return new AROverdueRow
            {
                DocumentId = d.Id, Number = d.Number, CustomerName = d.CustomerName, CustomerEmail = d.CustomerEmail,
                Due = d.EffectiveDue, Balance = d.Balance, DaysOverdue = days, Bucket = BucketFor(days),
            };
        }).ToList();
        var buckets = Labels.Select(l =>
        {
            var r = rows.Where(x => x.Bucket == l).ToList();
            return new ARAgingBucket { Label = l, Count = r.Count, Total = r.Sum(x => x.Balance) };
        }).ToList();
        return (rows, buckets);
    }
}
