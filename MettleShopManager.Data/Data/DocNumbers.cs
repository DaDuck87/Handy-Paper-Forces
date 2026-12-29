using System;
using System.Collections.Generic;
using System.Linq;

namespace MettleShopManager.Data;

/// <summary>
/// Record numbers in the old program's format: two-digit year, two-digit month, then a
/// three-digit count that starts over each month (December 2026 → 2612001, 2612002, ...).
/// Every series (invoices, estimates, work orders, projects, POs, RFQs, RFIs) counts on its own.
/// </summary>
public static class DocNumbers
{
    /// <summary>How the old program showed numbers: EST:2612001, WO:2612001, PRJ:, PO:, RFQ:, RFI:; invoices plain.</summary>
    public static string Label(string kind, int number) => kind switch
    {
        "Estimate" or "EST" => "EST:" + number,
        "WorkOrder" or "WO" => "WO:" + number,
        "Project" or "PRJ" => "PRJ:" + number,
        "PurchaseOrder" or "PO" => "PO:" + number,
        "Rfq" or "RFQ" => "RFQ:" + number,
        "Rfi" or "RFI" => "RFI:" + number,
        "ChangeOrder" or "CO" => "CO-" + number,
        _ => number.ToString(),
    };

    /// <summary>"Invoice 2612001" / "Estimate EST:2612001".</summary>
    public static string Title(object docType, int number) => $"{docType} {Label(docType.ToString() ?? "", number)}";

    /// <summary>The first number of the month, minus one (2612000 for December 2026).</summary>
    public static int MonthBase(DateTime? when = null)
    {
        var d = when ?? DateTime.Today;
        return ((d.Year % 100) * 100 + d.Month) * 1000;
    }

    /// <summary>The next free number this month, given the numbers already used in the series.</summary>
    public static int Next(IEnumerable<int> existing, DateTime? when = null)
    {
        var lo = MonthBase(when);
        var used = existing as ICollection<int> ?? existing.ToList();
        var high = used.Where(n => n > lo && n < lo + 1000).DefaultIfEmpty(lo).Max();
        var next = high + 1;
        var set = used as ISet<int> ?? used.ToHashSet();
        while (set.Contains(next)) next++;
        return next;
    }
}
