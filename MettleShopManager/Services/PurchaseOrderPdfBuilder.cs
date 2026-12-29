using System;
using System.IO;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MettleShopManager.Services;

/// <summary>Printable purchase order (old app's PO preview), with signature lines.</summary>
public static class PurchaseOrderPdfBuilder
{
    public static string Generate(int purchaseOrderId)
    {
        Paper.Setup();
        using var db = new AppDbContext();
        var co = db.Companies.Find(1) ?? new Company();
        var po = db.PurchaseOrders.Include(o => o.Items).Include(o => o.Vendor).Include(o => o.Project).First(o => o.Id == purchaseOrderId);
        // A PO for a project is filed with the project; others under the vendor.
        var folder = po.ProjectId is int pp ? AppDbContext.ProjectFolder(pp, "Purchase Orders") : AppDbContext.JobFolder(po.Vendor?.Name ?? "(no vendor)", null, "Vendors", "Purchase Orders");
        var path = Path.Combine(folder, $"PurchaseOrder-{po.Number}-{DateTime.Now:yyyyMMddHHmmss}.pdf");

        // Old app's PMPreview for a purchase order (no logo on these forms in the old program).
        QuestPDF.Fluent.Document.Create(doc => doc.Page(page =>
        {
            Paper.Setup(page);
            page.Content().Column(col =>
            {
                Paper.Head(col.Item(), co, false, "Purchase Order", po.NumberLabel, new[]
                {
                    $"Date: {po.Date:MM/dd/yyyy}",
                    po.DeliveryDate is DateTime dd ? $"Delivery needed by: {dd:MM/dd/yyyy}" : null,
                });
                col.Item().PaddingVertical(16.5f).Column(b =>
                {
                    Paper.Heading(b, "Vendor", 0);
                    var v = po.Vendor;
                    b.Item().Text(v?.Name is { Length: > 0 } vn ? vn : "—").Bold();
                    if (v != null)
                    {
                        var lines = new[] { v.Contact, v.Address, string.Join(" ", new[] { v.Phone, v.Email }.Where(x => !string.IsNullOrWhiteSpace(x))) }
                            .Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                        if (lines.Count > 0) b.Item().PaddingTop(9).Text(string.Join("\n", lines)).FontSize(Paper.Small);
                        if (!string.IsNullOrWhiteSpace(v.Terms)) b.Item().Text($"Terms: {v.Terms}").FontSize(Paper.Small);
                    }
                    if (po.Project != null)
                        b.Item().PaddingTop(6).Text(t => { t.Span("Project: ").Bold().FontSize(Paper.Small); t.Span(po.Project.Name + (string.IsNullOrWhiteSpace(po.Project.Location) ? "" : " · " + po.Project.Location)).FontSize(Paper.Small); });
                });

                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(cd => { cd.RelativeColumn(1.4f); cd.RelativeColumn(3.6f); cd.RelativeColumn(0.8f); cd.RelativeColumn(1.2f); cd.RelativeColumn(1.2f); });
                    t.Header(h => { Paper.Th(h, "Category"); Paper.Th(h, "Description"); Paper.Th(h, "Qty."); Paper.Th(h, "Unit cost"); Paper.Th(h, "Amount"); });
                    foreach (var it in po.Items)
                    {
                        Paper.TdText(t, it.Category);
                        Paper.TdText(t, it.Description);
                        Paper.TdText(t, $"{it.Qty:0.##}");
                        Paper.TdText(t, it.UnitCost.ToString("C"));
                        Paper.TdText(t, it.Amount.ToString("C"));
                    }
                });
                col.Item().PaddingTop(22).Row(r =>
                {
                    r.RelativeItem().PaddingRight(37.5f).Column(n => { Paper.Heading(n, "Notes", 0); Paper.Para(n, string.IsNullOrWhiteSpace(po.Notes) ? " " : po.Notes); });
                    var tot = new System.Collections.Generic.List<(string, string, bool)>();
                    if (po.Shipping > 0) tot.Add(("Shipping / other", po.Shipping.ToString("C"), false));
                    tot.Add(("Total", po.Total.ToString("C"), true));
                    Paper.Totals(r.ConstantItem(191), tot);
                });
                Paper.SignatureLines(col.Item(), ("Authorized by / date", null), ("Vendor acknowledgement / date", null));
            });
            Paper.Footer(page, co);
        })).GeneratePdfSafely(path);
        return path;
    }
}
