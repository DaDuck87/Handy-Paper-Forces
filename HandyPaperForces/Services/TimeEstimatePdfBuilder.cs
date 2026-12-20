using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HandyPaperForces.Data;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace HandyPaperForces.Services;

/// <summary>One printed estimator line (component row).</summary>
public record EstimatePrintLine(string Group, string Name, string Note, decimal MinEach, decimal QtyPer, string ScalesBy, bool Included, decimal Qty, decimal Minutes);

/// <summary>
/// The old Manufacturing Time Estimator's print preview (.estimator-print): a table per group (Component, Min each,
/// Qty per, Scales by, Include?, Total qty, Total min, Total hrs) with a group total, then "Total: N hours",
/// shop hours per day, workers on job, estimated shop days and calendar days.
/// </summary>
public static class TimeEstimatePdfBuilder
{
    public static string Generate(string name, DateTime date, string? system, string? inputs, IEnumerable<EstimatePrintLine> lines,
        decimal shopHours, decimal workers, decimal? laborCost = null)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var list = lines.ToList();
        var total = list.Sum(l => l.Minutes) / 60m;
        var shopDays = shopHours > 0 ? total / shopHours : 0;
        var calDays = workers > 0 ? shopDays / workers : 0;
        var safe = string.Concat((string.IsNullOrWhiteSpace(name) ? "Untitled" : name).Select(c => char.IsLetterOrDigit(c) ? c : '-'));
        var path = Path.Combine(AppDbContext.PdfFolder, $"TimeEstimate-{safe}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
        QuestPDF.Fluent.Document.Create(doc => doc.Page(page =>
        {
            Paper.Setup(page, false, 0.4f);
            page.DefaultTextStyle(x => x.FontFamily(Paper.Fonts).FontSize(10.5f).FontColor(QuestPDF.Helpers.Colors.Black));
            page.Content().Column(col =>
            {
                col.Item().PaddingBottom(4).Text($"Time Estimate · {(string.IsNullOrWhiteSpace(name) ? "Untitled" : name)}").FontSize(15.75f).Bold();
                col.Item().Text($"Date: {date:MM/dd/yyyy}" + (string.IsNullOrWhiteSpace(system) ? "" : $" · Fabrication style: {system}")).FontSize(9);
                if (!string.IsNullOrWhiteSpace(inputs)) col.Item().Text(inputs).FontSize(9);
                foreach (var g in list.GroupBy(l => string.IsNullOrWhiteSpace(l.Group) ? "Other" : l.Group))
                {
                    col.Item().PaddingTop(14).PaddingBottom(4).Text(g.Key).FontSize(15.75f).Bold();
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(cd => { cd.RelativeColumn(3); cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(1.1f); cd.RelativeColumn(0.9f); cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); });
                        t.Header(h =>
                        {
                            foreach (var x in new[] { "Component", "Min each", "Qty per", "Scales by", "Include?", "Total qty", "Total min", "Total hrs" }) Paper.Th(h, x);
                        });
                        foreach (var l in g)
                        {
                            Paper.Td(t, 9.75f).Column(c =>
                            {
                                c.Item().Text(l.Name).FontSize(9.75f);
                                if (!string.IsNullOrWhiteSpace(l.Note)) c.Item().Text(l.Note).FontSize(8.25f).FontColor("#5F7485");
                            });
                            Paper.TdText(t, l.MinEach.ToString("0.##"), size: 9.75f);
                            Paper.TdText(t, l.QtyPer.ToString("0.##"), size: 9.75f);
                            Paper.TdText(t, l.ScalesBy, size: 9.75f);
                            Paper.TdText(t, l.Included ? "☑" : "☐", size: 9.75f);
                            Paper.TdText(t, l.Qty.ToString("0.00"), size: 9.75f);
                            Paper.TdText(t, l.Minutes.ToString("0.0"), size: 9.75f);
                            Paper.TdText(t, (l.Minutes / 60m).ToString("0.00"), size: 9.75f);
                        }
                        t.Cell().ColumnSpan(7).BorderBottom(0.75f).BorderColor(Paper.Line).PaddingVertical(3).PaddingHorizontal(4.5f).Text($"{g.Key} total").Bold().FontSize(9.75f);
                        Paper.TdText(t, (g.Sum(l => l.Minutes) / 60m).ToString("0.00"), bold: true, size: 9.75f);
                    });
                }
                col.Item().PaddingTop(16).Text($"Total: {total:0.00} hours").FontSize(15.75f).Bold();
                col.Item().PaddingTop(8).Row(r =>
                {
                    void Cell(string label, string value) => r.RelativeItem().Column(c => { c.Item().Text(label).FontSize(9).Bold(); c.Item().Text(value); });
                    Cell("Shop hours per day", shopHours.ToString("0.##"));
                    Cell("Workers on job", workers.ToString("0.##"));
                    Cell("Est. shop days", shopDays.ToString("0.00"));
                    Cell("Est. calendar days", calDays.ToString("0.00"));
                });
                if (laborCost is decimal lc) col.Item().PaddingTop(8).Text($"Estimated labor cost: {lc:C}").FontSize(10.5f);
            });
        })).GeneratePdf(path);
        return path;
    }
}
