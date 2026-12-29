using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MettleShopManager.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MettleShopManager.Views
{
    public class GanttRow
    {
        public string Label { get; set; } = "";
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Kind { get; set; } = "task"; // task, phase, milestone, header
        public int Percent { get; set; }
        public bool Critical { get; set; }
        public bool Late { get; set; }
        public DateTime? BaselineStart { get; set; }
        public DateTime? BaselineEnd { get; set; }
        public int Indent { get; set; }
        public string Tip { get; set; } = "";
        /// <summary>Task status (Not Started / In Progress / Blocked / Complete...) -- colors the printed bar like the old app.</summary>
        public string Status { get; set; } = "";
        /// <summary>Phase or project color (#RRGGBB), when set.</summary>
        public string? Color { get; set; }
        /// <summary>Rows this one depends on (row index, link type FS/SS/FF/SF) -- drawn as links on the printout.</summary>
        public List<(int Row, string Type)> Preds { get; } = new();
        public object? Source { get; set; }
        /// <summary>Exact start/end (date and time) for tasks measured in hours; null = whole days.</summary>
        public DateTime? StartAt { get; set; }
        public DateTime? EndAt { get; set; }
        /// <summary>Several bars on one row (all-projects view: the same task in different projects).</summary>
        public List<GanttSegment> Segments { get; } = new();
        /// <summary>Links between grouped segments on rows that stack several projects:
        /// (row of the task waited on, its group, this row's group, link type).</summary>
        public List<(int Row, string From, string To, string Type)> SegPreds { get; } = new();
        /// <summary>This row stacks several projects' bars (each segment has a group).</summary>
        public bool Stacked => Segments.Count > 0 && Segments.All(g => g.Group != null);

        /// <summary>The stretches of time actually worked, one per working day (old-style bars): shop hours
        /// only, nights, weekends and days off left out. Empty for headers and milestones.</summary>
        /// <summary>The blocks of work the Gantt draws for a saved task (one per working day, per part for split
        /// tasks). Everything that shows a task by day (all-projects Gantt, calendar) uses this, so they match.</summary>
        public static List<(DateTime S, DateTime E)> TaskPieces(MettleShopManager.Models.ProjectTask t)
        {
            var probe = new GanttRow { Start = t.StartDate.Date, End = t.IsHourly ? t.EndMoment.Date : t.EndDate };
            if (!string.IsNullOrEmpty(t.Parts))
                foreach (var (ps, h) in MettleShopManager.Models.ProjectTask.ParseParts(t.Parts))
                {
                    var s = MettleShopManager.Models.ShopCalendar.NextWorkMoment(ps);
                    probe.Segments.Add(new GanttSegment(s, MettleShopManager.Models.ShopCalendar.AddWorkHours(s, h), "", ""));
                }
            else if (t.IsHourly) { probe.StartAt = t.StartMoment; probe.EndAt = t.EndMoment; }
            var pieces = probe.WorkPieces();
            if (pieces.Count == 0) pieces.Add((t.StartMoment, t.EndMoment));   // e.g. a kept date on a weekend (travel)
            return pieces;
        }

        public List<(DateTime S, DateTime E)> WorkPieces()
        {
            var result = new List<(DateTime, DateTime)>();
            if (Kind is "header" or "milestone") return result;
            var spans = new List<(DateTime, DateTime)>();
            static (DateTime, DateTime) Whole(DateTime a, DateTime b)
                => (a.Date + MettleShopManager.Models.ShopCalendar.OpenOn(a), b.Date + MettleShopManager.Models.ShopCalendar.CloseOn(b));
            if (Segments.Count > 0)
                foreach (var g in Segments)
                    spans.Add(g.Start.TimeOfDay == TimeSpan.Zero && g.End.TimeOfDay == TimeSpan.Zero ? Whole(g.Start, g.End) : (g.Start, g.End));
            else if (StartAt is DateTime sa && EndAt is DateTime ea) spans.Add((sa, ea));
            else spans.Add(Whole(Start, End));
            foreach (var (s, e) in spans)
                for (var day = s.Date; day <= e.Date && result.Count < 2000; day = day.AddDays(1))
                {
                    if (!MettleShopManager.Models.ShopCalendar.IsWorkDay(day)) continue;
                    var ps = day + MettleShopManager.Models.ShopCalendar.OpenOn(day);
                    var pe = day + MettleShopManager.Models.ShopCalendar.CloseOn(day);
                    if (s > ps) ps = s;
                    if (e < pe) pe = e;
                    if (pe > ps) result.Add((ps, pe));
                }
            result.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            return result;
        }
    }

    /// <summary>One bar (or one day's worked block) on a row. Group = blocks of the same task (drawn
    /// with end marks and dots between them, like the old chart); Phase = a thick phase bar; Tag = the
    /// project it belongs to (click to open it).</summary>
    public record GanttSegment(DateTime Start, DateTime End, string Color, string Tip, string? Group = null, bool Phase = false, object? Tag = null);
}

namespace MettleShopManager.Services
{
    using MettleShopManager.Views;

    /// <summary>
    /// The old app's printed Gantt (GanttSheet): Letter landscape, 0.4in margins, a title line with the date range,
    /// a 190px task column and a 780px chart, grey header band, day columns with weekends shaded, labels at the
    /// scale's major ticks, zebra rows, bars colored by status (orange outline = critical, red = late), progress
    /// stripe, milestone diamonds, phase bars, dependency links and a dashed orange "today" line. Rows that don't
    /// fit continue on further pages.
    /// </summary>
    public static class GanttPdfSheet
    {
        private const double LBL = 190, CW = 780, HDR = 44, MINRH = 14, PAGEH = 680;   // PAGEH + title + legend fits a landscape Letter page at the chart's width
        private static readonly string[] Mon = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Esc(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

        private static string StatusColor(GanttRow r)
        {
            var s = (r.Status ?? "").ToLowerInvariant();
            if (r.Percent >= 100 || s is "complete" or "completed" or "done") return "#2e9e5b";
            if (s == "blocked") return "#d64545";
            if (s == "in progress" || r.Percent > 0) return "#0038A8";
            return "#8a97a8";
        }

        /// <summary>The old "Fit all" scale for the project's span.</summary>
        public static string ZoomFor(int days) => days <= 21 ? "day" : days <= 140 ? "week" : days <= 700 ? "month" : "quarter";

        /// <summary>Points per day on the printout for each chart scale ("fit" = whole schedule on one page width).</summary>
        public static double PpdFor(string zoom, int totDays) => zoom switch
        {
            "hour" => 255, "day" => 30, "week" => 12, "month" => 4, "quarter" => 1.4, _ => CW / Math.Max(1, totDays),
        };

        public static void Generate(string path, string title, IList<GanttRow> rows, string scale = "fit")
        {
            Paper.Setup();
            var pages = Pages(title, rows, scale);
            QuestPDF.Fluent.Document.Create(doc =>
            {
                foreach (var (svg, w, h) in pages)
                    doc.Page(page =>
                    {
                        Paper.Setup(page, true, 0.4f);
                        page.Content().AlignTop().AlignLeft().Svg(svg).FitArea();   // never taller than the page
                    });
            }).GeneratePdfSafely(path);
        }

        public static List<(string Svg, double W, double H)> Pages(string title, IList<GanttRow> rows, string scale = "fit")
        {
            var dated = rows.Where(r => r.Kind != "header").ToList();
            var today = DateTime.Today;
            DateTime d0 = dated.Count > 0 ? dated.Min(r => r.Start).Date : today, d1 = dated.Count > 0 ? dated.Max(r => r.End).Date.AddDays(1) : today.AddDays(1);
            if (d1 <= d0) d1 = d0.AddDays(1);
            var totDays = (d1 - d0).Days;
            scale = (scale ?? "fit").ToLowerInvariant();
            var zoom = scale is "hour" or "day" or "week" or "month" or "quarter" ? scale : ZoomFor(totDays);
            double ppd = PpdFor(scale == zoom ? zoom : "fit", totDays);
            if (totDays * ppd < CW) ppd = CW / totDays;            // a short schedule still fills the page width
            // A scale too wide for one page continues on further pages, a slice of dates per page.
            int sliceDays = Math.Max(1, (int)Math.Floor(CW / ppd + 1e-9));
            var allD0 = d0; var allD1 = d1;
            var slices = new List<(DateTime A, DateTime B)>();
            for (var a = allD0; a < allD1; a = a.AddDays(sliceDays)) slices.Add((a, a.AddDays(sliceDays) < allD1 ? a.AddDays(sliceDays) : allD1));
            if (slices.Count > 60) { ppd = CW / totDays; slices = new() { (allD0, allD1) }; zoom = ZoomFor(totDays); }   // never hundreds of pages
            var result = new List<(string, double, double)>();
            for (int n = 0; n < slices.Count; n++)
                result.AddRange(SlicePages(title, rows, slices[n].A, slices[n].B, ppd, zoom, today, slices.Count > 1 ? $"part {n + 1} of {slices.Count}" : null));
            return result;
        }

        private static List<(string Svg, double W, double H)> SlicePages(string title, IList<GanttRow> rows, DateTime d0, DateTime d1, double ppd, string zoom, DateTime today, string? part)
        {
            double X(DateTime d) => LBL + (d.Date - d0).TotalDays * ppd;
            double XT(DateTime t) => LBL + (t - d0).TotalDays * ppd;
            // Only what falls inside this page's dates is drawn, and nothing is drawn past the chart's edges,
            // so a long schedule printed at a fine scale stays small and quick to open.
            const double Pad = 6;
            double XA = LBL - Pad, XB = LBL + CW + Pad;
            double Cl(double x) => Math.Max(XA, Math.Min(XB, x));
            bool Off(double a, double b) => b < XA || a > XB;

            double rowsAvail = PAGEH - HDR, RH; int per;
            var maxPerPage = Math.Max(1, (int)Math.Floor(rowsAvail / MINRH));
            if (rows.Count <= maxPerPage) { RH = rows.Count > 0 ? Math.Max(MINRH, Math.Min(24, Math.Floor(rowsAvail / rows.Count))) : 24; per = Math.Max(1, rows.Count); }
            else { RH = MINRH; per = maxPerPage; }
            var chunks = new List<List<int>>();
            for (int i = 0; i < rows.Count; i += per) chunks.Add(Enumerable.Range(i, Math.Min(per, rows.Count - i)).ToList());
            if (chunks.Count == 0) chunks.Add(new List<int>());
            var range = $"{d0:yyyy-MM-dd} to {d1.AddDays(-1):yyyy-MM-dd}";
            bool fine = zoom is "day" or "week" or "hour";
            bool fineNum = ppd >= 12 && zoom != "week";

            var major = new List<(DateTime d, string label, bool minor)>();
            for (var d = d0; d < d1; d = d.AddDays(1))
            {
                bool first = d == d0;
                if (zoom == "hour") major.Add((d, $"{d:ddd} {Mon[d.Month - 1]} {d.Day}", false));
                else if (zoom == "day" && (d.Day == 1 || first)) major.Add((d, $"{Mon[d.Month - 1]} {d.Year}", false));
                else if (zoom == "week" && (d.DayOfWeek == DayOfWeek.Monday || first)) major.Add((d, $"{Mon[d.Month - 1]} {d.Day}", true));
                else if (zoom == "month" && (d.Day == 1 || first)) major.Add((d, $"{Mon[d.Month - 1]} {d.Year}", false));
                else if (zoom == "quarter" && ((d.Month % 3 == 1 && d.Day == 1) || first)) major.Add((d, $"Q{(d.Month - 1) / 3 + 1} {d.Year}", false));
            }

            var result = new List<(string, double, double)>();
            for (int k = 0; k < chunks.Count; k++)
            {
                var ch = chunks[k];
                double H = HDR + ch.Count * RH + 26;
                double Yr(int i) => HDR + i * RH;
                var local = new Dictionary<int, int>();
                for (int i = 0; i < ch.Count; i++) local[ch[i]] = i;
                var sb = new StringBuilder();
                double W = LBL + CW;
                sb.Append($"<svg xmlns='http://www.w3.org/2000/svg' width='{F(W)}' height='{F(H + 22)}' viewBox='0 -22 {F(W)} {F(H + 22)}' font-family='Segoe UI,Arial,sans-serif' font-size='10'>");
                // Title line (.ghead)
                sb.Append($"<text x='0' y='-8' font-size='12' fill='#000'><tspan font-weight='700'>{Esc(title)}</tspan> Project Schedule: {zoom}{(part != null ? ", dates " + part : "")}{(chunks.Count > 1 ? ", rows continued" : "")}</text>");
                sb.Append($"<text x='{F(W)}' y='-8' font-size='10' text-anchor='end' fill='#000'>{(chunks.Count > 1 ? $"Page {k + 1} of {chunks.Count} · " : "")}{range}</text>");
                double bodyH = HDR + ch.Count * RH;
                sb.Append($"<rect x='0' y='0' width='{F(W)}' height='{F(HDR)}' fill='#eef2f5'/><text x='6' y='26' font-weight='700' font-size='11' fill='#000'>Task</text>");
                if (fine)
                    for (var d = d0; d < d1; d = d.AddDays(1))
                    {
                        sb.Append($"<line x1='{F(X(d))}' x2='{F(X(d))}' y1='24' y2='{F(bodyH)}' stroke='#e4e8eb'/>");
                        if (zoom == "hour")
                        {
                            if (!MettleShopManager.Models.ShopCalendar.IsWorkDay(d)) continue;
                            var open = MettleShopManager.Models.ShopCalendar.OpenOn(d); var close = MettleShopManager.Models.ShopCalendar.CloseOn(d);
                            for (var h = Math.Ceiling(open.TotalHours); h <= close.TotalHours; h++)
                            {
                                var hx = X(d) + h / 24.0 * ppd;
                                sb.Append($"<line x1='{F(hx)}' x2='{F(hx)}' y1='30' y2='{F(bodyH)}' stroke='#eef1f4'/><text x='{F(hx + 1)}' y='40' font-size='8' fill='#000'>{(h % 12 == 0 ? 12 : h % 12)}{(h < 12 ? "a" : "p")}</text>");
                            }
                        }
                        else if (fineNum) sb.Append($"<text x='{F(X(d) + 2)}' y='38' fill='#000'>{d.Day}</text>");
                    }
                foreach (var (d, label, minor) in major)
                    sb.Append($"<line x1='{F(X(d))}' x2='{F(X(d))}' y1='4' y2='{F(bodyH)}' stroke='#9aa5b1' stroke-width='{(minor ? 1 : 1.3)}'/><text x='{F(X(d) + 3)}' y='16' font-weight='700' font-size='{(minor ? 10 : 11)}' fill='#000'>{label}</text>");
                sb.Append($"<line x1='0' x2='{F(W)}' y1='{F(HDR)}' y2='{F(HDR)}' stroke='#9aa5b1'/>");
                for (int i = 0; i < ch.Count; i++)
                {
                    var r = rows[ch[i]];
                    var fs = Math.Max(8, Math.Min(11, RH - 5));
                    if (r.Kind == "header")
                    {
                        sb.Append($"<rect x='0' y='{F(Yr(i))}' width='{F(W)}' height='{F(RH)}' fill='#e4e9ee'/>");
                        sb.Append($"<text x='6' y='{F(Yr(i) + RH - RH / 3)}' font-size='{F(fs)}' font-weight='700' fill='#000'>{Esc(Trunc(r.Label, 120))}</text>");
                        continue;
                    }
                    sb.Append($"<rect x='0' y='{F(Yr(i))}' width='{F(W)}' height='{F(RH)}' fill='{(i % 2 == 1 ? "#fafbfc" : "#fff")}'/>");
                    bool phase = r.Kind == "phase";
                    sb.Append($"<text x='{F(phase ? 6 : 6 + 10 * Math.Max(1, r.Indent))}' y='{F(Yr(i) + RH - RH / 3)}' font-size='{F(fs)}' font-weight='{(phase ? 700 : 400)}' fill='#000'>{Esc(Trunc(r.Label, phase ? 34 : 32))}</text>");
                }
                // Weekends and days off shaded (over the row stripes).
                if (fine)
                    for (var d = d0; d < d1; d = d.AddDays(1))
                        if (!MettleShopManager.Models.ShopCalendar.IsWorkDay(d))
                            sb.Append($"<rect x='{F(X(d))}' y='{F(HDR)}' width='{F(ppd)}' height='{F(bodyH - HDR)}' fill='#8a97a8' fill-opacity='.13'/>");
                sb.Append($"<line x1='{F(LBL)}' x2='{F(LBL)}' y1='0' y2='{F(bodyH)}' stroke='#9aa5b1'/>");
                sb.Append($"<clipPath id='gc{k}'><rect x='{F(LBL)}' y='{F(HDR)}' width='{F(CW)}' height='{F(bodyH - HDR)}'/></clipPath><g clip-path='url(#gc{k})'>");
                if (today >= d0 && today <= d1)
                    sb.Append($"<line x1='{F(X(today) + ppd / 2)}' x2='{F(X(today) + ppd / 2)}' y1='{F(HDR)}' y2='{F(bodyH)}' stroke='#FF5910' stroke-dasharray='4 3'/>");
                // links between stacked bars (all-projects chart)
                for (int i = 0; i < ch.Count; i++)
                    foreach (var (p, from, to, type) in rows[ch[i]].SegPreds)
                    {
                        if (!local.TryGetValue(p, out var pi)) continue;
                        var fs = rows[p].Segments.Where(g => g.Group == from).ToList(); var ts = rows[ch[i]].Segments.Where(g => g.Group == to).ToList();
                        if (fs.Count == 0 || ts.Count == 0) continue;
                        double x1 = XT(type is "SS" or "SF" ? fs.Min(g => g.Start) : fs.Max(g => g.End)), x2 = XT(type is "FF" or "SF" ? ts.Max(g => g.End) : ts.Min(g => g.Start));
                        if (Off(Math.Min(x1, x2), Math.Max(x1 + 4, x2))) continue;
                        double y1 = Yr(pi) + RH / 2, y2 = Yr(i) + RH / 2;
                        sb.Append($"<path d='M{F(Cl(x1))} {F(y1)}H{F(Cl(x1 + 4))}V{F(y2)}H{F(Cl(x2 - 1))}' fill='none' stroke='#8a96a3' stroke-width='0.8'/>");
                    }
                // dependency links
                for (int i = 0; i < ch.Count; i++)
                {
                    var r = rows[ch[i]];
                    foreach (var (p, type) in r.Preds)
                    {
                        if (!local.TryGetValue(p, out var pi)) continue;
                        var a = rows[p];
                        bool fsT = type is "FS" or "FF" or "" or null;
                        var (aS, aE) = Ends(a); var (rS, rE) = Ends(r);
                        double x1 = fsT ? XT(aE) : XT(aS), x2 = type is "FF" or "SF" ? XT(rE) : XT(rS);
                        double y1 = Yr(pi) + RH / 2, y2 = Yr(i) + RH / 2;
                        if (Off(Math.Min(x1, x2), Math.Max(x1 + 4, x2))) continue;
                        if (x2 < XA || x2 > XB || x1 < XA || x1 > XB)
                        {
                            sb.Append($"<path d='M{F(Cl(x1))} {F(y1)}H{F(Cl(x1 + 4))}V{F(y2)}H{F(Cl(x2 - 1))}' fill='none' stroke='#8a96a3' stroke-width='0.8'/>");
                            continue;
                        }
                        sb.Append($"<path d='M{F(x1)} {F(y1)}H{F(x1 + 4)}V{F(y2)}H{F(x2 - 1)}' fill='none' stroke='#8a96a3' stroke-width='0.8'/><polygon points='{F(x2)},{F(y2)} {F(x2 - 4)},{F(y2 - 2.5)} {F(x2 - 4)},{F(y2 + 2.5)}' fill='#8a96a3'/>");
                    }
                }
                for (int i = 0; i < ch.Count; i++)
                {
                    var r = rows[ch[i]];
                    if (r.Kind == "header") continue;
                    if (r.Stacked)
                    {
                        double sm = Yr(i) + RH / 2, sth = Math.Max(3, Math.Min(7, RH / 3)), sch = Math.Max(6, Math.Min(12, RH - 6));
                        foreach (var grp in r.Segments.GroupBy(g => g.Group))
                        {
                            var parts = grp.OrderBy(g => g.Start).ToList();
                            var scol = string.IsNullOrEmpty(parts[0].Color) ? "#0038A8" : parts[0].Color;
                            double sprev = double.NaN;
                            foreach (var g in parts)
                            {
                                double px = XT(g.Start), pw = Math.Max(1.5, XT(g.End) - px);
                                if (!g.Phase && !double.IsNaN(sprev) && px > sprev + 1 && !Off(sprev + 1, px - 1))
                                    sb.Append($"<line x1='{F(Cl(sprev + 1))}' x2='{F(Cl(px - 1))}' y1='{F(sm)}' y2='{F(sm)}' stroke='{scol}' stroke-width='1.4' stroke-linecap='round' stroke-dasharray='0.1 3.5'/>");
                                sprev = px + pw;
                                if (Off(px, px + pw)) continue;
                                var cx0 = Cl(px); var cw = Math.Max(1, Cl(px + pw) - cx0);
                                sb.Append($"<rect x='{F(cx0)}' y='{F(sm - sth / 2)}' width='{F(cw)}' height='{F(sth)}' fill='{scol}'/>");
                                if (!g.Phase && pw >= 3)
                                    sb.Append($"<rect x='{F(px)}' y='{F(sm - sch / 2)}' width='1.6' height='{F(sch)}' fill='{scol}'/><rect x='{F(px + pw - 1.6)}' y='{F(sm - sch / 2)}' width='1.6' height='{F(sch)}' fill='{scol}'/>");
                            }
                        }
                        continue;
                    }
                    double bh = Math.Max(6, RH - 10), y = Yr(i) + (RH - bh) / 2;
                    double x0 = X(r.Start), w = Math.Max(3, X(r.End.AddDays(1)) - x0);
                    if (r.Kind == "phase")
                    {
                        if (Off(x0, x0 + w)) continue;
                        var px0 = Cl(x0); w = Math.Max(1, Cl(x0 + w) - px0); x0 = px0;
                        sb.Append($"<rect x='{F(x0)}' y='{F(y + Math.Max(2, bh / 3))}' width='{F(w)}' height='{F(Math.Max(3, bh / 2))}' fill='{r.Color ?? "#000"}'/>");
                        continue;
                    }
                    var col = r.Color ?? StatusColor(r);
                    if (r.Kind == "milestone")
                    {
                        sb.Append($"<polygon points='{F(x0)},{F(y + bh / 2)} {F(x0 + bh / 2)},{F(y)} {F(x0 + bh)},{F(y + bh / 2)} {F(x0 + bh / 2)},{F(y + bh)}' fill='{col}'/>");
                        continue;
                    }
                    // Old style: a short block for each working day's hours, end caps, dots over the time not worked.
                    var capCol = r.Late ? "#d64545" : r.Critical ? "#FF5910" : col;
                    var pcs = r.WorkPieces();
                    if (pcs.Count == 0) pcs.Add((r.Start, r.End.AddDays(1)));
                    double mid = Yr(i) + RH / 2, thick = Math.Max(3, Math.Min(7, RH / 3)), capH = Math.Max(6, Math.Min(12, RH - 6));
                    double prevR = double.NaN, firstX = XT(pcs[0].S), lastX = XT(pcs[^1].E);
                    foreach (var (ps, pe) in pcs)
                    {
                        double px = XT(ps), pw = Math.Max(1.5, XT(pe) - px);
                        if (!double.IsNaN(prevR) && px > prevR + 1 && !Off(prevR + 1, px - 1))
                        {
                            double lx1 = Cl(prevR + 1), lx2 = Cl(px - 1);
                            if (lx2 > lx1 + 0.5)
                                sb.Append($"<line x1='{F(lx1)}' x2='{F(lx2)}' y1='{F(mid)}' y2='{F(mid)}' stroke='#6b7785' stroke-width='1.4' stroke-linecap='round' stroke-dasharray='0.1 3.5'/>");
                        }
                        prevR = px + pw;
                        if (Off(px, px + pw)) continue;
                        sb.Append($"<rect x='{F(px)}' y='{F(mid - thick / 2)}' width='{F(pw)}' height='{F(thick)}' fill='{col}'/>");
                        if (pw >= 3)
                            sb.Append($"<rect x='{F(px)}' y='{F(mid - capH / 2)}' width='1.6' height='{F(capH)}' fill='{capCol}'/><rect x='{F(px + pw - 1.6)}' y='{F(mid - capH / 2)}' width='1.6' height='{F(capH)}' fill='{capCol}'/>");
                    }
                    if (r.Percent > 0 && !Off(firstX, lastX))
                        sb.Append($"<rect x='{F(Cl(firstX))}' y='{F(mid + thick / 2 + 0.5)}' width='{F(Math.Max(0, Cl(firstX + (lastX - firstX) * Math.Min(100, r.Percent) / 100.0) - Cl(firstX)))}' height='1.6' fill='#2e9e5b'/>");
                    if (lastX >= XA && lastX < XB - 20)
                        sb.Append($"<text x='{F(lastX + 4)}' y='{F(mid + 3)}' font-size='{F(Math.Max(7, Math.Min(9, RH - 7)))}' fill='#333'>{Esc(Trunc(r.Label, 40))}</text>");
                }
                sb.Append("</g>");
                sb.Append($"<text x='0' y='{F(bodyH + 16)}' font-size='9' fill='#333'>Orange end marks = critical path · red end marks = late · dots = time not being worked · dashed orange line = today{(fine ? " · shaded columns = weekends and days off" : "")}</text>");
                sb.Append("</svg>");
                result.Add((sb.ToString(), W, H));
            }
            return result;
        }

        /// <summary>Exact start and end of a row's work (time of day counts).</summary>
        private static (DateTime S, DateTime E) Ends(GanttRow r)
        {
            var p = r.WorkPieces();
            return p.Count > 0 ? (p[0].S, p[^1].E) : (r.Start, r.End.AddDays(1));
        }

        private static string Trunc(string s, int n) => s.Length <= n ? s : s[..n];
    }
}
