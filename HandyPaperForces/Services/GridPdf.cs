using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using HandyPaperForces.Data;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace HandyPaperForces.Services;

/// <summary>
/// The old app's "Print preview" of an on-screen page: prints what a list page shows (its tables with their
/// headings) on plain paper in the same style as the old report previews. Used for pages that had no
/// dedicated printout (Job Profit, AR Aging, 1099...).
/// </summary>
public static class GridPdf
{
    public static void Export(Window? owner, string title, string? caption, params (string? Heading, DataGrid Grid)[] sections)
    {
        try
        {
            QuestPDF.Settings.License = LicenseType.Community;
            var tables = sections.Select(s => (s.Heading, Read(s.Grid))).ToList();
            var wide = tables.Any(t => t.Item2.Head.Length > 6);
            var safe = string.Concat(title.Select(c => char.IsLetterOrDigit(c) ? c : '-'));
            var path = Path.Combine(AppDbContext.PdfFolder, $"{safe}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
            QuestPDF.Fluent.Document.Create(c => c.Page(page =>
            {
                Paper.Setup(page, wide, 0.4f);
                page.DefaultTextStyle(x => x.FontFamily(Paper.Fonts).FontSize(10.5f).FontColor(QuestPDF.Helpers.Colors.Black));
                page.Content().Column(col =>
                {
                    col.Item().PaddingVertical(14).Text(title).FontSize(15.75f).Bold();
                    if (!string.IsNullOrWhiteSpace(caption)) col.Item().PaddingBottom(8).Text(caption).FontSize(9);
                    foreach (var (heading, (head, rows, right)) in tables)
                    {
                        if (!string.IsNullOrWhiteSpace(heading)) col.Item().PaddingTop(12).PaddingBottom(6).Text(heading).FontSize(12).Bold();
                        if (rows.Count == 0) { col.Item().Padding(9).Text("Nothing to show.").FontSize(9.75f); continue; }
                        Paper.ReportTable(col, head, rows, null, right);
                    }
                });
            })).GeneratePdf(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner!, "Couldn't make the PDF: " + ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static (string[] Head, List<string[]> Rows, bool[] Right) Read(DataGrid g)
    {
        var cols = g.Columns.Where(c => c.Visibility == Visibility.Visible).OrderBy(c => c.DisplayIndex)
            .Select(c => (Header: c.Header?.ToString() ?? "", Binding: (c as DataGridBoundColumn)?.Binding as Binding))
            .Where(c => c.Binding != null).ToList();
        var rows = new List<string[]>();
        var items = g.ItemsSource?.Cast<object>() ?? g.Items.Cast<object>();
        foreach (var item in items)
        {
            if (item == CollectionView.NewItemPlaceholder) continue;
            rows.Add(cols.Select(c => Format(Eval(item, c.Binding!.Path?.Path), c.Binding.StringFormat)).ToArray());
        }
        var right = cols.Select(c => (c.Binding!.StringFormat ?? "").Contains('C')).ToArray();
        return (cols.Select(c => c.Header).ToArray(), rows, right);
    }

    private static object? Eval(object? o, string? path)
    {
        if (string.IsNullOrEmpty(path) || path == ".") return o;
        foreach (var part in path.Split('.'))
        {
            if (o == null) return null;
            o = o.GetType().GetProperty(part)?.GetValue(o);
        }
        return o;
    }

    private static string Format(object? v, string? fmt)
    {
        if (v == null) return "";
        if (string.IsNullOrEmpty(fmt)) return v is IFormattable f0 ? f0.ToString(null, CultureInfo.CurrentCulture) : v.ToString() ?? "";
        try
        {
            if (fmt.Contains('{')) return string.Format(CultureInfo.CurrentCulture, fmt, v);
            return v is IFormattable f ? f.ToString(fmt, CultureInfo.CurrentCulture) : v.ToString() ?? "";
        }
        catch { return v.ToString() ?? ""; }
    }
}
