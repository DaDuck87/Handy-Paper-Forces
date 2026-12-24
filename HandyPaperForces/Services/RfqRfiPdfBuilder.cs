using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HandyPaperForces.Services;

/// <summary>Printable RFQ and RFI (the old app's PMPreview for "Request for Quotation" / "Request for Information").</summary>
public static class RfqRfiPdfBuilder
{
    public static string GenerateRfq(int rfqId)
    {
        Paper.Setup();
        using var db = new AppDbContext();
        var co = db.Companies.Find(1) ?? new Company();
        var r = db.Rfqs.Include(x => x.Items).Include(x => x.Vendors).Include(x => x.Project).First(x => x.Id == rfqId);
        var path = Path.Combine(r.ProjectId is int qp ? AppDbContext.ProjectFolder(qp, "RFQs") : AppDbContext.JobFolder("(no project)", null, "Clients", "RFQs"), $"RFQ-{r.Number}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
        Build(co, "Request for Quotation", r.Number, r.Date, r.Due is DateTime d ? $"Quotes due: {d:MM/dd/yyyy}" : null, col =>
        {
            col.Item().PaddingVertical(16.5f).Column(b =>
            {
                if (r.Project != null) b.Item().Text(t => { t.Span("Project: ").Bold().FontSize(Paper.Small); t.Span(r.Project.Name + (string.IsNullOrWhiteSpace(r.Project.Location) ? "" : " · " + r.Project.Location)).FontSize(Paper.Small); });
                if (!string.IsNullOrWhiteSpace(r.Subject)) b.Item().Text(t => { t.Span("Subject: ").Bold().FontSize(Paper.Small); t.Span(r.Subject).FontSize(Paper.Small); });
            });
            Paper.Heading(col, "Scope of work", 0);
            Paper.Para(col, string.IsNullOrWhiteSpace(r.Scope) ? " " : r.Scope);
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cd => { cd.RelativeColumn(4); cd.RelativeColumn(1); cd.RelativeColumn(1); });
                t.Header(h => { Paper.Th(h, "Item"); Paper.Th(h, "Qty."); Paper.Th(h, "Unit"); });
                foreach (var it in r.Items)
                {
                    Paper.TdText(t, it.Description);
                    Paper.TdText(t, $"{it.Qty:0.##}");
                    Paper.TdText(t, it.Unit);
                }
            });
            col.Item().PaddingTop(9).Text($"Please reply with your total price, lead time and terms{(r.Due is DateTime due ? $" by {due:MM/dd/yyyy}" : "")}.").FontSize(Paper.Small);
        }, path);
        return path;
    }

    public static string GenerateRfi(int rfiId)
    {
        Paper.Setup();
        using var db = new AppDbContext();
        var co = db.Companies.Find(1) ?? new Company();
        var r = db.Rfis.Include(x => x.Project).First(x => x.Id == rfiId);
        var path = Path.Combine(r.ProjectId is int ip ? AppDbContext.ProjectFolder(ip, "RFIs") : AppDbContext.JobFolder("(no project)", null, "Clients", "RFIs"), $"RFI-{r.Number}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
        Build(co, "Request for Information", r.Number, r.Date, r.Due is DateTime d ? $"Response needed by: {d:MM/dd/yyyy}" : null, col =>
        {
            col.Item().PaddingVertical(16.5f).Column(b =>
            {
                Paper.Heading(b, "To", 0);
                b.Item().Text(string.IsNullOrWhiteSpace(r.ToName) ? "—" : r.ToName).Bold();
                var lines = new[] { r.ToCompany, r.ToEmail }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                if (lines.Count > 0) b.Item().PaddingTop(9).Text(string.Join("\n", lines)).FontSize(Paper.Small);
                if (r.Project != null) b.Item().PaddingTop(6).Text(t => { t.Span("Project: ").Bold().FontSize(Paper.Small); t.Span(r.Project.Name + (string.IsNullOrWhiteSpace(r.Project.Location) ? "" : " · " + r.Project.Location)).FontSize(Paper.Small); });
                if (!string.IsNullOrWhiteSpace(r.Subject)) b.Item().Text(t => { t.Span("Subject: ").Bold().FontSize(Paper.Small); t.Span(r.Subject).FontSize(Paper.Small); });
                b.Item().Text(t => { t.Span("Priority: ").Bold().FontSize(Paper.Small); t.Span(r.Priority).FontSize(Paper.Small); });
            });
            Paper.Heading(col, "Question", 0);
            Paper.Para(col, string.IsNullOrWhiteSpace(r.Question) ? " " : r.Question);
            if (!string.IsNullOrWhiteSpace(r.Response) || r.ResponseDate != null)
            {
                Paper.Heading(col, "Response" + (r.ResponseDate is DateTime rd ? $" ({rd:MM/dd/yyyy})" : ""));
                Paper.Para(col, r.Response);
            }
            if (r.CostImpact != 0 || r.ScheduleImpactDays != 0)
                col.Item().Text(t =>
                {
                    t.Span("Cost impact: ").Bold().FontSize(Paper.Small); t.Span(r.CostImpact.ToString("C")).FontSize(Paper.Small);
                    t.Span(" · ").FontSize(Paper.Small); t.Span("Schedule impact: ").Bold().FontSize(Paper.Small); t.Span($"{r.ScheduleImpactDays} days").FontSize(Paper.Small);
                });
        }, path);
        return path;
    }

    private static void Build(Company co, string title, int number, DateTime date, string? dueLine, Action<ColumnDescriptor> body, string path)
    {
        // Old PMPreview paper (no logo on RFQs / RFIs in the old program).
        QuestPDF.Fluent.Document.Create(doc => doc.Page(page =>
        {
            Paper.Setup(page);
            page.Content().Column(col =>
            {
                Paper.Head(col.Item(), co, false, title, (title.Contains("Quotation") ? "RFQ:" : "RFI:") + number, new[] { $"Date: {date:MM/dd/yyyy}", dueLine });
                body(col);
            });
            Paper.Footer(page, co);
        })).GeneratePdfSafely(path);
    }

    /// <summary>Opens an email draft (old app's "Save PDF &amp; email") and shows the PDF in its folder to attach.</summary>
    public static void Email(string to, string subject, string body, string pdfPath)
    {
        var url = $"mailto:{Uri.EscapeDataString(to)}?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(body)}";
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{pdfPath}\"") { UseShellExecute = true }); } catch { }
    }
}
