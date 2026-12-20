using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HandyPaperForces.Services;

/// <summary>Client statement of open invoices (old app's "Print statement" / "Email statement").</summary>
public static class StatementPdfBuilder
{
    public static string Text(Client c, List<HandyPaperForces.Models.Document> open, Company co)
    {
        var lines = string.Join("\n", open.Select(d => $"Invoice #{d.Number} (due {d.EffectiveDue:MM/dd/yyyy}): {d.Balance:C}"));
        return $"Hello{(string.IsNullOrWhiteSpace(c.Contact) ? "" : " " + c.Contact)},\n\nThis is a statement of open invoices for {c.Name} as of {DateTime.Today:MM/dd/yyyy}:\n\n" +
               $"{lines}\n\nTotal due: {open.Sum(d => d.Balance):C}\n\nThank you,\n{co.Name}\n{co.Phone}";
    }

    public static string Generate(Client c, List<HandyPaperForces.Models.Document> open, Company co)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var path = Path.Combine(AppDbContext.JobFolder(c.Name, null), $"Statement-{Safe(c.Name)}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
        QuestPDF.Fluent.Document.Create(doc => doc.Page(page =>
        {
            // Old app's statementOf() layout, printed from its print preview (0.4in margins, 14px text).
            Paper.Setup(page, false, 0.4f);
            page.DefaultTextStyle(x => x.FontFamily(Paper.Fonts).FontSize(10.5f).FontColor("#111111"));
            page.Header().Column(col =>
            {
                col.Item().Row(row =>
                {
                    row.RelativeItem().Column(h =>
                    {
                        h.Item().Text(co.Name).FontSize(21).Bold().FontColor("#0038A8");
                        if (!string.IsNullOrWhiteSpace(co.Address)) h.Item().Text(co.Address).FontSize(9).FontColor("#555555");
                        h.Item().Text(string.Join(" · ", new[] { co.Phone, co.Email }.Where(s => !string.IsNullOrWhiteSpace(s)))).FontSize(9).FontColor("#555555");
                    });
                    row.ConstantItem(160).AlignRight().Column(h =>
                    {
                        h.Item().AlignRight().Text("STATEMENT").FontSize(15.75f).Bold();
                        h.Item().AlignRight().Text($"As of {DateTime.Today:MM/dd/yyyy}").FontSize(9);
                    });
                });
                col.Item().PaddingTop(10.5f).LineHorizontal(3).LineColor("#FF5910");
            });
            page.Content().PaddingTop(16).Column(col =>
            {
                col.Item().Text("STATEMENT FOR").FontSize(8.25f).FontColor("#555555");
                col.Item().Text(string.IsNullOrWhiteSpace(c.Company) ? c.Name : c.Company).Bold();
                if (!string.IsNullOrWhiteSpace(c.Contact)) col.Item().Text($"Attn: {c.Contact}");
                if (!string.IsNullOrWhiteSpace(c.Address)) col.Item().Text(c.Address);
                if (open.Count == 0) { col.Item().PaddingTop(20).Text("No open invoices. Thank you!"); return; }
                col.Item().PaddingTop(16.5f).DefaultTextStyle(x => x.FontSize(9.75f)).Table(t =>
                {
                    t.ColumnsDefinition(cd => { cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(2); cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); });
                    t.Header(h =>
                    {
                        foreach (var x in new[] { "Invoice", "Date", "Due", "Total", "Paid", "Balance due" })
                            h.Cell().BorderBottom(1.5f).BorderColor("#333333").Padding(3).Element(e => x is "Total" or "Paid" or "Balance due" ? e.AlignRight() : e).Text(x).Bold();
                    });
                    foreach (var d in open)
                    {
                        var over = (DateTime.Today - d.EffectiveDue).Days;
                        t.Cell().BorderBottom(0.75f).BorderColor("#DDDDDD").Padding(3).Text($"#{d.Number}");
                        t.Cell().BorderBottom(0.75f).BorderColor("#DDDDDD").Padding(3).Text(d.Date.ToString("MM/dd/yyyy"));
                        t.Cell().BorderBottom(0.75f).BorderColor("#DDDDDD").Padding(3).Text(x =>
                        {
                            x.Span(d.EffectiveDue.ToString("MM/dd/yyyy"));
                            if (over > 0) x.Span($" ({over} days overdue)").Bold().FontColor("#C0392B");
                        });
                        t.Cell().BorderBottom(0.75f).BorderColor("#DDDDDD").Padding(3).AlignRight().Text(d.Total.ToString("C"));
                        t.Cell().BorderBottom(0.75f).BorderColor("#DDDDDD").Padding(3).AlignRight().Text(d.AmountPaid.ToString("C"));
                        t.Cell().BorderBottom(0.75f).BorderColor("#DDDDDD").Padding(3).AlignRight().Text(d.Balance.ToString("C"));
                    }
                });
                col.Item().PaddingTop(13.5f).AlignRight().Text($"Total due: {open.Sum(d => d.Balance):C}").FontSize(15.75f).Bold();
            });
        })).GeneratePdf(path);
        return path;
    }

    private static string Safe(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
}
