using System;
using System.IO;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace MettleShopManager.Services;

/// <summary>Printable change order: the priced work, what it does to the contract, and signature lines. The shop's costs aren't printed.</summary>
public static class ChangeOrderPdfBuilder
{
    public static string Generate(int id)
    {
        Paper.Setup();
        using var db = new AppDbContext();
        var co = db.Companies.Find(1) ?? new Company();
        var c = db.ChangeOrders.Include(x => x.Items).Include(x => x.Project).ThenInclude(p => p!.Client).First(x => x.Id == id);
        var p = c.Project!;
        // The contract as it stood before this change: the ones approved earlier (all approved ones, while this is waiting).
        var before = p.ContractValue + db.ChangeOrders.Include(x => x.Items).Where(x => x.ProjectId == p.Id && x.Id != id && x.Status == ChangeOrder.Approved).ToList()
            .Where(x => !c.IsApproved || x.ApprovedAt < c.ApprovedAt || (x.ApprovedAt == c.ApprovedAt && x.Number < c.Number)).Sum(x => x.Price);
        var path = DocumentPdfBuilder.WritablePath(Path.Combine(AppDbContext.ProjectFolder(p.Id, "Change Orders"), $"Change-Order-{c.Number}.pdf"));

        QuestPDF.Fluent.Document.Create(doc => doc.Page(page =>
        {
            Paper.Setup(page);
            page.Content().Column(col =>
            {
                Paper.Head(col.Item(), co, true, "Change Order", c.NumberLabel, new[] { $"Date: {c.Date:MM/dd/yyyy}", $"Project: {p.NumberLabel}" });
                col.Item().PaddingVertical(16.5f).Column(b =>
                {
                    Paper.Heading(b, "To", 0);
                    var cl = p.Client;
                    b.Item().Text(string.IsNullOrWhiteSpace(cl?.Company) ? cl?.Name ?? "—" : cl.Company).Bold();
                    var lines = new[] { string.IsNullOrWhiteSpace(cl?.Contact) ? null : "Attn: " + cl.Contact, cl?.Address, cl?.Phone, cl?.Email }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                    if (lines.Count > 0) b.Item().PaddingTop(4).Text(string.Join("\n", lines)).FontSize(Paper.Small);
                    b.Item().PaddingTop(6).Text(t => { t.Span("Project: ").Bold().FontSize(Paper.Small); t.Span(p.Name + (string.IsNullOrWhiteSpace(p.Location) ? "" : " · " + p.Location)).FontSize(Paper.Small); });
                });
                Paper.Heading(col, c.Title, 0);
                Paper.Para(col, c.Description);
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(cd => { cd.RelativeColumn(4); cd.RelativeColumn(0.9f); cd.RelativeColumn(0.8f); cd.RelativeColumn(1.4f); cd.RelativeColumn(1.4f); });
                    t.Header(h => { Paper.Th(h, "Description"); Paper.Th(h, "Qty."); Paper.Th(h, "Unit"); Paper.Th(h, "Price"); Paper.Th(h, "Amount"); });
                    foreach (var i in c.Items.OrderBy(i => i.SortOrder))
                    {
                        Paper.TdText(t, i.Description);
                        Paper.TdText(t, $"{i.Qty:0.##}");
                        Paper.TdText(t, i.Unit);
                        Paper.TdText(t, i.UnitPrice.ToString("C"));
                        Paper.TdText(t, i.Amount.ToString("C"));
                    }
                });
                col.Item().ShowEntire().Column(end =>
                {
                    end.Item().PaddingTop(16).Row(row =>
                    {
                        row.RelativeItem().PaddingRight(30).Column(n =>
                        {
                            if (c.ExtraDays != 0) Paper.Para(n, $"This change {(c.ExtraDays > 0 ? "adds" : "takes off")} {Math.Abs(c.ExtraDays)} day{(Math.Abs(c.ExtraDays) == 1 ? "" : "s")}{(c.ExtraDays > 0 ? " to" : " from")} the job.");
                            Paper.Para(n, "Amounts are before sales tax. The rest of the contract stays the same.");
                            if (c.IsApproved)
                                Paper.Para(n, $"Approved by {c.ApprovedBy} on {c.ApprovedAt:MM/dd/yyyy} ({c.ApprovalMethod}{(string.IsNullOrWhiteSpace(c.ApprovalReference) ? "" : ": " + c.ApprovalReference)}).");
                        });
                        Paper.Totals(row.ConstantItem(230), new[]
                        {
                            ("Contract before", before.ToString("C"), false),
                            ("This change", c.Price.ToString("C"), false),
                            ("New contract", (before + c.Price).ToString("C"), true),
                        });
                    });
                    Paper.SignatureLines(end.Item(), ("Customer signature" + (c.SignatureImage is { Length: > 0 } ? $": {c.ApprovedBy}, {c.ApprovedAt:MM/dd/yyyy}" : " and date"), c.SignatureImage), ($"{co.Name} signature and date", null));
                });
            });
            Paper.Footer(page, co);
        })).GeneratePdfSafely(path);
        return path;
    }
}
