using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using MettleShopManager.Models;

namespace MettleShopManager.Data;

/// <summary>One result of the global search.</summary>
public record SearchHit(string Kind, int Id, string Title, string Detail, object Record);

/// <summary>
/// The global search: any part of a name, email, phone, job or description, ignoring case, and
/// record numbers either bare (2612001) or the way they are printed (EST:2612001, WO:2612001, PO:...).
/// </summary>
public static class SearchService
{
    /// <summary>The search box above the invoice and estimate lists: number (bare or printed, e.g.
    /// EST:2612001), customer, company, status, job or project, ignoring case.</summary>
    public static bool ListMatches(Document d, string? text)
    {
        var q = (text ?? "").Trim();
        if (q.Length == 0) return true;
        var hay = $"{d.Number} {d.NumberLabel} {d.NumberLabel.Replace(":", "")} {d.CustomerName} {d.CustomerCompany} {d.Status} {d.Job} {d.Project?.Name}";
        return hay.Contains(q, StringComparison.OrdinalIgnoreCase)
               || hay.Contains(q.Replace(":", "").Replace(" ", ""), StringComparison.OrdinalIgnoreCase);
    }

    /// <param name="mayOpen">Which kinds of record the person may see; the others are left out.</param>
    public static List<SearchHit> Find(string? text, Func<string, bool> mayOpen) =>
        Find(text).Where(h => mayOpen(h.Kind)).ToList();

    public static List<SearchHit> Find(string? text)
    {
        var hits = new List<SearchHit>();
        var term = (text ?? "").Trim();
        if (term.Length == 0) return hits;
        // "EST: 2612001", "est2612001", "#2612001" all mean the same number.
        var compact = new string(term.Where(c => !char.IsWhiteSpace(c) && c != ':' && c != '#').ToArray());

        bool M(string? s) => !string.IsNullOrEmpty(s) && s.Contains(term, StringComparison.OrdinalIgnoreCase);
        bool N(int number, string label) =>
            number.ToString().Contains(compact, StringComparison.OrdinalIgnoreCase)
            || label.Replace(":", "").Contains(compact, StringComparison.OrdinalIgnoreCase);

        using var db = new AppDbContext();
        foreach (var c in db.Clients.ToList())
            if (M(c.Company) || M(c.Contact) || M(c.Email) || M(c.Phone) || M(c.DisplayName))
                hits.Add(new("Client", c.Id, c.Company, c.Contact, c));
        foreach (var v in db.Vendors.ToList())
            if (M(v.Name) || M(v.Contact) || M(v.Email) || M(v.Phone))
                hits.Add(new("Vendor", v.Id, v.Name, v.Contact, v));
        foreach (var d in db.Documents.ToList())
            if (M(d.CustomerName) || M(d.CustomerCompany) || M(d.Job) || N(d.Number, d.NumberLabel))
                hits.Add(new(d.Type == DocType.Invoice ? "Invoice" : "Estimate", d.Id, $"{d.NumberLabel} - {d.CustomerName}", d.Job, d));
        foreach (var w in db.WorkOrders.ToList())
            if (M(w.Job) || M(w.Description) || N(w.Number, DocNumbers.Label("WO", w.Number)))
                hits.Add(new("Work Order", w.Id, $"WO:{w.Number} - {w.Job}", w.Description, w));
        foreach (var p in db.Projects.ToList())
            if (M(p.Name) || M(p.Location) || N(p.Number, DocNumbers.Label("PRJ", p.Number)))
                hits.Add(new("Project", p.Id, p.Name, DocNumbers.Label("PRJ", p.Number), p));
        foreach (var o in db.PurchaseOrders.ToList())
            if (M(o.Notes) || N(o.Number, DocNumbers.Label("PO", o.Number)))
                hits.Add(new("Purchase Order", o.Id, DocNumbers.Label("PO", o.Number), o.Notes, o));
        foreach (var q in db.Rfqs.ToList())
            if (M(q.Subject) || N(q.Number, DocNumbers.Label("RFQ", q.Number)))
                hits.Add(new("RFQ", q.Id, $"{DocNumbers.Label("RFQ", q.Number)} - {q.Subject}", "", q));
        foreach (var r in db.Rfis.ToList())
            if (M(r.Subject) || N(r.Number, DocNumbers.Label("RFI", r.Number)))
                hits.Add(new("RFI", r.Id, $"{DocNumbers.Label("RFI", r.Number)} - {r.Subject}", "", r));
        foreach (var c in db.ChangeOrders.Include(c => c.Project).ToList())
            if (M(c.Title) || M(c.Description) || M(c.Project?.Name) || compact.Equals(c.NumberLabel, StringComparison.OrdinalIgnoreCase) || compact.Equals("CO" + c.Number, StringComparison.OrdinalIgnoreCase))
                hits.Add(new("Change Order", c.Id, $"{c.NumberLabel} - {c.Title}", c.Project?.Name ?? "", c));
        foreach (var p in db.Parts.ToList())
            if (M(p.PartNumber) || M(p.Name) || M(p.Description))
                hits.Add(new("Part", p.Id, p.ToString(), p.Description, p));
        foreach (var h in db.HouseParts.ToList())
            if (M(h.PartNumber) || M(h.Name) || M(h.Description))
                hits.Add(new("House Part", h.Id, string.IsNullOrWhiteSpace(h.PartNumber) ? h.Name : $"{h.PartNumber} - {h.Name}", h.Description, h));
        foreach (var e in db.Employees.ToList())
            if (M(e.Name) || M(e.Email) || M(e.Phone))
                hits.Add(new("Employee", e.Id, e.Name, e.Email, e));
        foreach (var x in db.Expenses.ToList())
            if (M(x.Description) || M(x.VendorName) || M(x.Reference))
                hits.Add(new("Expense", x.Id, x.Description, $"{x.VendorName} - {x.Amount:C}", x));
        return hits;
    }
}
