using System;
using System.IO;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HandyPaperForces.Services;

/// <summary>Printable purchase order (old app's PO preview), with signature lines.</summary>
public static class PurchaseOrderPdfBuilder
{
    public static string Generate(int purchaseOrderId)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        using var db = new AppDbContext();
        var co = db.Companies.Find(1) ?? new Company();
        var po = db.PurchaseOrders.Include(o => o.Items).Include(o => o.Vendor).Include(o => o.Project).First(o => o.Id == purchaseOrderId);
        var path = Path.Combine(AppDbContext.JobFolder(po.Vendor?.Name ?? "(no vendor)", po.Project?.Name, "Vendors"), $"PurchaseOrder-{po.Number}-{DateTime.Now:yyyyMMddHHmmss}.pdf");

        QuestPDF.Fluent.Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.Letter);
            page.Margin(40);
            page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().Column(col =>
            {
                col.Item().Row(row =>
                {
                    row.RelativeItem().Column(h =>
                    {
                        h.Item().Text(co.Name).FontSize(18).Bold().FontColor("#0038A8");
                        if (!string.IsNullOrWhiteSpace(co.Address)) h.Item().Text(co.Address).FontSize(9);
                        h.Item().Text(string.Join(" · ", new[] { co.Phone, co.Email }.Where(s => !string.IsNullOrWhiteSpace(s)))).FontSize(9);
                    });
                    row.ConstantItem(200).AlignRight().Column(h =>
                    {
                        h.Item().AlignRight().Text("PURCHASE ORDER").FontSize(15).Bold();
                        h.Item().AlignRight().Text($"#{po.Number}").Bold();
                        h.Item().AlignRight().Text($"Date: {po.Date:MM/dd/yyyy}");
                        if (po.DeliveryDate is DateTime dd) h.Item().AlignRight().Text($"Delivery needed by: {dd:MM/dd/yyyy}");
                    });
                });
                col.Item().PaddingTop(8).LineHorizontal(3).LineColor("#FF5910");
            });
            page.Content().PaddingTop(14).Column(col =>
            {
                col.Item().Text("VENDOR").FontSize(8).FontColor(Colors.Grey.Darken1);
                var v = po.Vendor;
                col.Item().Text(v?.Name ?? "—").Bold();
                if (v != null)
                {
                    if (!string.IsNullOrWhiteSpace(v.Contact)) col.Item().Text($"Attn: {v.Contact}");
                    if (!string.IsNullOrWhiteSpace(v.Address)) col.Item().Text(v.Address);
                    var ph = string.Join(" · ", new[] { v.Phone, v.Email }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    if (ph.Length > 0) col.Item().Text(ph);
                    if (!string.IsNullOrWhiteSpace(v.Terms)) col.Item().Text($"Terms: {v.Terms}");
                }
                if (po.Project != null)
                    col.Item().PaddingTop(6).Text(t => { t.Span("Project: ").Bold(); t.Span(po.Project.Name + (string.IsNullOrWhiteSpace(po.Project.Location) ? "" : " · " + po.Project.Location)); });

                col.Item().PaddingTop(14).Table(t =>
                {
                    t.ColumnsDefinition(cd => { cd.RelativeColumn(1.2f); cd.RelativeColumn(3); cd.RelativeColumn(0.7f); cd.RelativeColumn(1); cd.RelativeColumn(1); });
                    t.Header(h =>
                    {
                        foreach (var x in new[] { "Category", "Description", "Qty", "Unit cost", "Amount" })
                            h.Cell().Background("#0F2A5E").Padding(5).Text(x).FontColor(Colors.White).Bold().FontSize(9);
                    });
                    foreach (var it in po.Items)
                    {
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(it.Category);
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(it.Description);
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text($"{it.Qty:0.##}");
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(it.UnitCost.ToString("C"));
                        t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(5).AlignRight().Text(it.Amount.ToString("C"));
                    }
                });
                col.Item().PaddingTop(10).Row(r =>
                {
                    r.RelativeItem().Column(n =>
                    {
                        if (!string.IsNullOrWhiteSpace(po.Notes)) { n.Item().Text("Notes").Bold(); n.Item().Text(po.Notes); }
                    });
                    r.ConstantItem(200).Column(tot =>
                    {
                        if (po.Shipping != 0) tot.Item().AlignRight().Text($"Shipping / other: {po.Shipping:C}");
                        tot.Item().AlignRight().Text($"Total: {po.Total:C}").FontSize(14).Bold();
                    });
                });
                col.Item().PaddingTop(50).Row(r =>
                {
                    r.RelativeItem().PaddingRight(20).Column(s => { s.Item().LineHorizontal(0.7f); s.Item().Text("Authorized by / date").FontSize(8); });
                    r.RelativeItem().PaddingLeft(20).Column(s => { s.Item().LineHorizontal(0.7f); s.Item().Text("Vendor acknowledgement / date").FontSize(8); });
                });
            });
            page.Footer().AlignCenter().Text($"{co.Name} · {co.Address} · {co.Phone} · {co.Email}").FontSize(8).FontColor(Colors.Grey.Darken1);
        })).GeneratePdf(path);
        return path;
    }
}
