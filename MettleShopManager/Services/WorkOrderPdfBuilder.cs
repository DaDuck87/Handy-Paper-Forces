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

/// <summary>Printable work order, laid out like the old app's work order preview.</summary>
public static class WorkOrderPdfBuilder
{
    public static string Generate(int workOrderId)
    {
        using var db = new AppDbContext();
        var wo = db.WorkOrders.Include(w => w.Client).Include(w => w.Project).Include(w => w.Tasks).Include(w => w.Photos)
            .First(w => w.Id == workOrderId);
        var co = db.Companies.Find(1) ?? new Company();
        Paper.Setup();
        var path = Path.Combine(wo.MakeHousePartId != null ? AppDbContext.JobFolder("Shop", "In-house production", "Manufacturing", "Work Orders")
            : wo.ProjectId is int wp ? AppDbContext.ProjectFolder(wp, "Work Orders")
            : AppDbContext.JobFolder(wo.Client?.Name ?? "(no client)", null, "Clients", "Work Orders"), $"WorkOrder-{wo.Number}-{DateTime.Now:yyyyMMddHHmmss}.pdf");

        // Old app's WOPreview paper.
        QuestPDF.Fluent.Document.Create(c => c.Page(page =>
        {
            Paper.Setup(page);
            page.Content().Column(col =>
            {
                Paper.Head(col.Item(), co, true, "Work Order", wo.NumberLabel, new[]
                {
                    $"Scheduled: {(wo.ScheduledDate?.ToString("MM/dd/yyyy") ?? "—")}",
                    $"Priority: {wo.Priority} · {wo.Status}",
                });

                col.Item().PaddingVertical(16.5f).Column(b =>
                {
                    Paper.Heading(b, "Customer", 0);
                    var cl = wo.Client;
                    var head = cl == null ? "—" : !string.IsNullOrWhiteSpace(cl.Company) ? cl.Company : cl.Name;
                    b.Item().Text(string.IsNullOrWhiteSpace(head) ? "—" : head).Bold();
                    if (cl != null && !string.IsNullOrWhiteSpace(cl.Company) && cl.Name != cl.Company) b.Item().Text(cl.Name);
                    if (!string.IsNullOrWhiteSpace(cl?.Contact)) b.Item().Text($"Attn: {cl!.Contact}");
                    var lines = new[] { cl?.Address, cl?.Phone, cl?.Email }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                    if (lines.Count > 0) b.Item().PaddingTop(9).Text(string.Join("\n", lines)).FontSize(Paper.Small);
                    if (!string.IsNullOrWhiteSpace(wo.Job))
                        b.Item().PaddingTop(6).Text(t => { t.Span("Job location: ").Bold().FontSize(Paper.Small); t.Span(wo.Job).FontSize(Paper.Small); });
                    if (wo.Project != null)
                        b.Item().Text(t => { t.Span("Project: ").Bold().FontSize(Paper.Small); t.Span(wo.Project.Name).FontSize(Paper.Small); });
                    b.Item().PaddingTop(6).Text(t =>
                    {
                        t.Span("Assigned to: ").Bold().FontSize(Paper.Small); t.Span(string.IsNullOrWhiteSpace(wo.AssignedTo) ? "—" : wo.AssignedTo).FontSize(Paper.Small);
                        if (wo.EstimatedHours > 0) { t.Span(" · ").FontSize(Paper.Small); t.Span("Est. hours: ").Bold().FontSize(Paper.Small); t.Span(wo.EstimatedHours.ToString("0.##")).FontSize(Paper.Small); }
                    });
                });

                Paper.Heading(col, "Work to be done", 0);
                Paper.Para(col, wo.Description);
                if (wo.Tasks.Count > 0)
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cd => { cd.ConstantColumn(40); cd.RelativeColumn(); });
                        t.Header(h => { Paper.Th(h, "Done"); Paper.Th(h, "Task"); });
                        foreach (var x in wo.Tasks.OrderBy(x => x.SortOrder))
                        {
                            Paper.TdText(t, x.Done ? "☑" : "☐");
                            Paper.TdText(t, x.Text);
                        }
                    });
                if (!string.IsNullOrWhiteSpace(wo.Materials)) { Paper.Heading(col, "Materials needed"); Paper.Para(col, wo.Materials); }
                if (!string.IsNullOrWhiteSpace(wo.Notes)) { Paper.Heading(col, "Notes"); Paper.Para(col, wo.Notes); }

                var photos = wo.Photos.Select(p => (p, full: Path.Combine(AppDbContext.FilesFolder, p.RelativePath)))
                    .Where(x => File.Exists(x.full)).ToList();
                if (photos.Count > 0)
                {
                    Paper.Heading(col, "Photos");
                    // .pgrid: two columns, photos up to 3in tall, caption "Before · caption".
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cd => { cd.RelativeColumn(); cd.RelativeColumn(); });
                        foreach (var (p, full) in photos)
                            t.Cell().Padding(3.75f).ShowEntire().Column(pc =>
                            {
                                pc.Item().MaxHeight(216).Image(File.ReadAllBytes(full)).FitArea();
                                pc.Item().Text(p.Kind + (string.IsNullOrWhiteSpace(p.Caption) ? "" : " · " + p.Caption)).FontSize(8.25f);
                            });
                    });
                }

                Paper.SignatureLines(col.Item(),
                    ("Technician signature / date", null),
                    ("Customer sign-off / date" + (wo.SignedOn.HasValue ? $" · {wo.SignedOn:MM/dd/yyyy}" : ""), wo.SignatureImage));
            });
            Paper.Footer(page, co);
        })).GeneratePdfSafely(path);
        return path;
    }
}
