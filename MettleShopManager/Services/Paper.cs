using System;
using System.Collections.Generic;
using System.Linq;
using MettleShopManager.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MettleShopManager.Services;

/// <summary>
/// The old program's printed "paper" look (style.css .paper / .paperHead / .bill / .paperBottom / .total / .sig / footer),
/// shared by every PDF so invoices, estimates, work orders, POs, RFQs and RFIs print the way they used to:
/// Letter page with 0.55" margins, Segoe UI, black text, the company block top-left with the document title
/// top-right, a 4px orange rule under the heading, plain tables with uppercase headings and light row lines,
/// a totals box on the right with blue rules above Total / Balance due, and a centered one-line footer.
/// Sizes are the old CSS pixel sizes converted to points (1px = 0.75pt).
/// </summary>
public static class Paper
{
    /// <summary>QuestPDF set-up, called before any printout is made. Since QuestPDF 2026.9 the
    /// library ignores installed fonts unless told otherwise; our printouts use Segoe UI (Windows),
    /// so system fonts are switched back on, and a missing font falls back to another one instead
    /// of stopping the printout.</summary>
    public static void Setup()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = true;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
    }

    public const string Orange = "#FF5910";
    public const string Blue = "#0038A8";
    public const string Ink = "#0F2A5E";
    public const string Line = "#DFE7EC";
    public const string Line2 = "#CBD7DE";
    public const string Muted = "#5F7485";

    public const float Body = 11.25f;   // 15px
    public const float Small = 9f;      // 12px (.paper p)
    public const float H1 = 18.75f;     // 25px
    public const float H2 = 16.9f;      // 1.5em
    public const float H3 = 9.75f;      // 13px
    public const float ThSize = 8.25f;  // 11px
    public const float Foot = 7.5f;     // 10px

    public static readonly string[] Fonts = { "Segoe UI", "Arial", "Liberation Sans", "DejaVu Sans" };

    public static void Setup(PageDescriptor page, bool landscape = false, float marginInches = 0.55f)
    {
        page.Size(landscape ? PageSizes.Letter.Landscape() : PageSizes.Letter);
        page.Margin(marginInches, Unit.Inch);
        page.PageColor(Colors.White);
        page.DefaultTextStyle(x => x.FontFamily(Fonts).FontSize(Body).FontColor(Colors.Black));
    }

    /// <summary>.paperHead: logo + company name (h1) + address/phone/email on the left; document title, number and date lines on the right; 4px orange rule.</summary>
    public static void Head(IContainer container, Company co, bool showLogo, string title, string number, IEnumerable<string?> lines)
    {
        container.Column(col =>
        {
            col.Item().PaddingBottom(12.75f).Row(row =>
            {
                row.RelativeItem().Column(c =>
                {
                    if (showLogo && co.Logo is { Length: > 0 })
                        c.Item().PaddingBottom(6).MaxHeight(42).MaxWidth(150).Image(co.Logo).FitArea();
                    c.Item().Text(co.Name).FontSize(H1).Bold();
                    if (!string.IsNullOrWhiteSpace(co.Address)) c.Item().PaddingTop(6).Text(co.Address).FontSize(Small);
                    var contact = string.Join(" · ", new[] { co.Phone, co.Email }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    if (contact.Length > 0) c.Item().Text(contact).FontSize(Small);
                    if (!string.IsNullOrWhiteSpace(co.Website)) c.Item().Text(co.Website).FontSize(Small);
                });
                row.AutoItem().PaddingLeft(20).Column(c =>
                {
                    c.Item().Text(title.ToUpperInvariant()).FontSize(H2).Bold();
                    c.Item().Text(number).Bold();
                    var ls = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
                    if (ls.Count > 0) c.Item().PaddingTop(6).Column(p => { foreach (var l in ls) p.Item().Text(l!).FontSize(Small); });
                });
            });
            col.Item().LineHorizontal(3).LineColor(Orange);
        });
    }

    /// <summary>.paper h3: 13px bold section heading.</summary>
    public static void Heading(ColumnDescriptor col, string text, float top = 7.5f) =>
        col.Item().PaddingTop(top).PaddingBottom(3).Text(text).FontSize(H3).Bold();

    /// <summary>.paper p: 12px paragraph.</summary>
    public static void Para(ColumnDescriptor col, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text)) col.Item().PaddingBottom(6).Text(text).FontSize(Small);
    }

    /// <summary>A table heading cell (th: 11px, bold, uppercase, bottom rule).</summary>
    public static void Th(TableCellDescriptor h, string text, bool right = false)
    {
        var c = h.Cell().BorderBottom(0.75f).BorderColor(Line).PaddingVertical(6).PaddingHorizontal(6.75f);
        (right ? c.AlignRight() : c).Text(text.ToUpperInvariant()).FontSize(ThSize).Bold();
    }

    /// <summary>A table body cell (td: 11px 9px padding, bottom rule).</summary>
    public static IContainer Td(TableDescriptor t, float size = Body) =>
        t.Cell().BorderBottom(0.75f).BorderColor(Line).PaddingVertical(size < Body ? 3 : 8.25f).PaddingHorizontal(size < Body ? 4.5f : 6.75f);

    public static void TdText(TableDescriptor t, string? text, bool right = false, bool bold = false, float size = Body)
    {
        var c = Td(t, size);
        var span = (right ? c.AlignRight() : c).Text(text ?? "").FontSize(size);
        if (bold) span.Bold();
    }

    /// <summary>.total: "label ...... value" lines; big lines (h2) get the 2px blue rule above them.</summary>
    public static void Totals(IContainer container, IEnumerable<(string Label, string Value, bool Big)> rows)
    {
        container.Column(c =>
        {
            foreach (var (label, value, big) in rows)
            {
                var item = big ? c.Item().PaddingTop(9).BorderTop(1.5f).BorderColor(Blue).PaddingTop(9) : c.Item().PaddingVertical(8);
                item.Row(r =>
                {
                    r.RelativeItem().Text(label).FontSize(big ? H2 : Body).Bold(big);
                    r.AutoItem().Text(value).FontSize(big ? H2 : Body).Bold();
                });
            }
        });
    }

    private static TextSpanDescriptor Bold(this TextSpanDescriptor s, bool on) => on ? s.Bold() : s;

    /// <summary>.sig: signature lines side by side, each with a rule above its caption (and an optional image over it).</summary>
    public static void SignatureLines(IContainer container, params (string Caption, byte[]? Image)[] lines)
    {
        container.PaddingTop(25.5f).Row(r =>
        {
            for (int i = 0; i < lines.Length; i++)
            {
                var (caption, img) = lines[i];
                if (i > 0) r.ConstantItem(30);
                var cell = r.RelativeItem();
                cell.Column(c =>
                {
                    if (img is { Length: > 0 }) c.Item().MaxHeight(52).Image(img).FitArea();
                    c.Item().BorderTop(0.75f).BorderColor(Colors.Black).PaddingTop(4.5f).Text(caption).FontSize(Small);
                });
            }
        });
    }

    /// <summary>.paper footer: thin top rule, centered "Company · address · phone · email".</summary>
    public static void Footer(PageDescriptor page, Company co)
    {
        page.Footer().BorderTop(0.75f).BorderColor(Line).PaddingTop(7.5f).AlignCenter()
            .Text(string.Join(" · ", new[] { co.Name, co.Address, co.Phone, co.Email }.Where(s => !string.IsNullOrWhiteSpace(s))))
            .FontSize(Foot);
    }

    /// <summary>A simple report page in the old print-preview style: heading, optional caption, table with uppercase headings and a bold total row.</summary>
    public static void ReportTable(ColumnDescriptor col, string[] head, IEnumerable<string[]> rows, string[]? total, bool[]? rightAlign = null, float[]? widths = null)
    {
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(cd => { for (int i = 0; i < head.Length; i++) cd.RelativeColumn(widths != null && i < widths.Length ? widths[i] : 1); });
            t.Header(h => { for (int i = 0; i < head.Length; i++) Th(h, head[i], rightAlign?[i] == true); });
            foreach (var r in rows)
                for (int i = 0; i < head.Length; i++) TdText(t, i < r.Length ? r[i] : "", rightAlign?[i] == true, false, 9.75f);
            if (total != null)
                for (int i = 0; i < head.Length; i++) TdText(t, i < total.Length ? total[i] : "", rightAlign?[i] == true, true, 9.75f);
        });
    }
}
