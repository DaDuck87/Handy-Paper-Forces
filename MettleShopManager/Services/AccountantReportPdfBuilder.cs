using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.ViewModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using PdfDocument = QuestPDF.Fluent.Document;

namespace MettleShopManager.Services;

public static class AccountantReportPdfBuilder
{
    public static string ExpensesLabel(bool payroll) => payroll ? "Total expenses" : "Total expenses (payroll not included)";
    public static string NetLabel(bool payroll) => payroll ? "Net income" : "Net income before payroll";

    public static string Generate(DateTime from, DateTime to, decimal totalRevenue, decimal totalExpenses,
        IEnumerable<AccountantCategoryRow> expensesByCategory, bool includesPayroll = true)
    {
        var fileName = $"AccountantReport-{from:yyyyMMdd}-{to:yyyyMMdd}.pdf";
        var path = DocumentPdfBuilder.WritablePath(Path.Combine(AppDbContext.PdfFolder, fileName));

        Paper.Setup();

        // Same print style as the old program's report previews.
        PdfDocument.Create(container =>
        {
            container.Page(page =>
            {
                Paper.Setup(page, false, 0.4f);
                page.DefaultTextStyle(x => x.FontFamily(Paper.Fonts).FontSize(10.5f).FontColor(Colors.Black));
                page.Content().Column(col =>
                {
                    col.Item().PaddingVertical(14).Text($"Accountant Report · {from:MM/dd/yyyy} – {to:MM/dd/yyyy}").FontSize(15.75f).Bold();
                    Paper.ReportTable(col, new[] { "Item", "Amount" }, new[]
                    {
                        new[] { "Revenue (payments received)", totalRevenue.ToString("C") },
                        new[] { ExpensesLabel(includesPayroll), totalExpenses.ToString("C") },
                    }, new[] { NetLabel(includesPayroll), (totalRevenue - totalExpenses).ToString("C") }, new[] { false, true }, new[] { 3f, 1.5f });
                    col.Item().PaddingTop(18).PaddingBottom(6).Text("Expenses by category").FontSize(12).Bold();
                    var rows = expensesByCategory.ToList();
                    Paper.ReportTable(col, new[] { "Category", "Total" }, rows.Select(r => new[] { r.Category, r.Total.ToString("C") }),
                        new[] { "Total", rows.Sum(r => r.Total).ToString("C") }, new[] { false, true }, new[] { 3f, 1.5f });
                });
            });
        }).GeneratePdfSafely(path);

        return path;
    }
}
