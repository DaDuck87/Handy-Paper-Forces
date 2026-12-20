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

/// <summary>Printable work order, laid out like the old app's work order preview.</summary>
public static class WorkOrderPdfBuilder
{
    public static string Generate(int workOrderId)
    {
        using var db = new AppDbContext();
        var wo = db.WorkOrders.Include(w => w.Client).Include(w => w.Project).Include(w => w.Tasks).Include(w => w.Photos)
            .First(w => w.Id == workOrderId);
        var co = db.Companies.Find(1) ?? new Company();
        QuestPDF.Settings.License = LicenseType.Community;
        var path = Path.Combine(wo.MakeHousePartId != null ? AppDbContext.JobFolder("Shop", "In-house production", "Manufacturing")
            : AppDbContext.JobFolder(wo.Client?.Name ?? "(no client)", wo.Project?.Name), $"WorkOrder-{wo.Number}-{DateTime.Now:yyyyMMddHHmmss}.pdf");

        QuestPDF.Fluent.Document.Create(c => c.Page(page =>
        {
            page.Size(PageSizes.Letter);
            page.Margin(36);
            page.DefaultTextStyle(x => x.FontSize(10));
            page.Header().Column(col =>
            {
                col.Item().Row(row =>
                {
                    row.RelativeItem().Column(h =>
                    {
                        if (co.Logo is { Length: > 0 }) h.Item().Height(45).AlignLeft().Image(co.Logo).FitArea();
                        h.Item().Text(co.Name).FontSize(16).Bold();
                        if (!string.IsNullOrWhiteSpace(co.Address)) h.Item().Text(co.Address);
                        h.Item().Text(string.Join(" · ", new[] { co.Phone, co.Email }.Where(s => !string.IsNullOrWhiteSpace(s))));
                    });
                    row.ConstantItem(200).AlignRight().Column(h =>
                    {
                        h.Item().AlignRight().Text("WORK ORDER").FontSize(16).Bold();
                        h.Item().AlignRight().Text($"#{wo.Number}").Bold();
                        h.Item().AlignRight().Text($"Scheduled: {(wo.ScheduledDate?.ToString("MM/dd/yyyy") ?? "—")}");
                        h.Item().AlignRight().Text($"Priority: {wo.Priority} · {wo.Status}");
                    });
                });
                col.Item().PaddingTop(8).LineHorizontal(1);
            });
            page.Content().PaddingTop(10).Column(col =>
            {
                col.Item().Text("Customer").Bold();
                if (wo.Client != null)
                {
                    col.Item().Text(wo.Client.Name).SemiBold();
                    if (!string.IsNullOrWhiteSpace(wo.Client.Contact)) col.Item().Text($"Attn: {wo.Client.Contact}");
                    if (!string.IsNullOrWhiteSpace(wo.Client.Address)) col.Item().Text(wo.Client.Address);
                    col.Item().Text(string.Join("  ", new[] { wo.Client.Phone, wo.Client.Email }.Where(s => !string.IsNullOrWhiteSpace(s))));
                }
                if (!string.IsNullOrWhiteSpace(wo.Job)) col.Item().PaddingTop(4).Text(t => { t.Span("Job location: ").Bold(); t.Span(wo.Job); });
                if (wo.Project != null) col.Item().Text(t => { t.Span("Project: ").Bold(); t.Span(wo.Project.Name); });
                col.Item().Text(t =>
                {
                    t.Span("Assigned to: ").Bold(); t.Span(string.IsNullOrWhiteSpace(wo.AssignedTo) ? "—" : wo.AssignedTo);
                    if (wo.EstimatedHours > 0) { t.Span("  ·  Est. hours: ").Bold(); t.Span(wo.EstimatedHours.ToString("0.##")); }
                });

                col.Item().PaddingTop(12).Text("Work to be done").Bold().FontSize(12);
                col.Item().Text(wo.Description);
                if (wo.Tasks.Count > 0)
                    col.Item().PaddingTop(6).Table(t =>
                    {
                        t.ColumnsDefinition(cd => { cd.ConstantColumn(40); cd.RelativeColumn(); });
                        t.Header(h => { h.Cell().Text("Done").Bold(); h.Cell().Text("Task").Bold(); });
                        foreach (var x in wo.Tasks.OrderBy(x => x.SortOrder))
                        {
                            t.Cell().Text(x.Done ? "☑" : "☐");
                            t.Cell().Text(x.Text);
                        }
                    });
                if (!string.IsNullOrWhiteSpace(wo.Materials)) { col.Item().PaddingTop(10).Text("Materials needed").Bold(); col.Item().Text(wo.Materials); }
                if (!string.IsNullOrWhiteSpace(wo.Notes)) { col.Item().PaddingTop(10).Text("Notes").Bold(); col.Item().Text(wo.Notes); }

                var photos = wo.Photos.Select(p => (p, full: Path.Combine(AppDbContext.FilesFolder, p.RelativePath)))
                    .Where(x => File.Exists(x.full)).ToList();
                if (photos.Count > 0)
                {
                    col.Item().PaddingTop(10).Text("Photos").Bold();
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cd => { cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); });
                        foreach (var (p, full) in photos)
                            t.Cell().Padding(4).Column(pc =>
                            {
                                pc.Item().Height(110).Image(File.ReadAllBytes(full)).FitArea();
                                pc.Item().Text(p.Kind + (string.IsNullOrWhiteSpace(p.Caption) ? "" : " · " + p.Caption)).FontSize(8);
                            });
                    });
                }

                col.Item().PaddingTop(30).Row(row =>
                {
                    row.RelativeItem().BorderTop(1).PaddingTop(4).Text("Technician signature / date");
                    row.ConstantItem(40);
                    row.RelativeItem().Column(sc =>
                    {
                        if (wo.SignatureImage is { Length: > 0 }) sc.Item().Height(45).Image(wo.SignatureImage).FitArea();
                        sc.Item().BorderTop(1).PaddingTop(4).Text("Customer sign-off / date" + (wo.SignedOn.HasValue ? $" · {wo.SignedOn:MM/dd/yyyy}" : ""));
                    });
                });
            });
            page.Footer().AlignCenter().Text($"{co.Name} · {co.Address} · {co.Phone} · {co.Email}").FontSize(8).FontColor(Colors.Grey.Darken1);
        })).GeneratePdf(path);
        return path;
    }
}
