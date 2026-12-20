using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HandyPaperForces.Services;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HandyPaperForces.Views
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
    }

    public record GanttSegment(DateTime Start, DateTime End, string Color, string Tip);
}

namespace HandyPaperForces.Services
{
    using HandyPaperForces.Views;

    /// <summary>
    /// The old app's printed Gantt (GanttSheet): Letter landscape, 0.4in margins, a title line with the date range,
    /// a 190px task column and a 780px chart, grey header band, day columns with weekends shaded, labels at the
    /// scale's major ticks, zebra rows, bars colored by status (orange outline = critical, red = late), progress
    /// stripe, milestone diamonds, phase bars, dependency links and a dashed orange "today" line. Rows that don't
    /// fit continue on further pages.
    /// </summary>
    public static class GanttPdfSheet
    {
        private const double LBL = 190, CW = 780, HDR = 44, MINRH = 16, PAGEH = 730;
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

        public static void Generate(string path, string title, IList<GanttRow> rows)
        {
            QuestPDF.Settings.License = LicenseType.Community;
            var pages = Pages(title, rows);
            QuestPDF.Fluent.Document.Create(doc =>
            {
                foreach (var (svg, w, h) in pages)
                    doc.Page(page =>
                    {
                        Paper.Setup(page, true, 0.4f);
                        page.Content().AlignTop().AlignLeft().Svg(svg).FitWidth();
                    });
            }).GeneratePdf(path);
        }

        public static List<(string Svg, double W, double H)> Pages(string title, IList<GanttRow> rows)
        {
            var dated = rows.Where(r => r.Kind != "header").ToList();
            var today = DateTime.Today;
            DateTime d0 = dated.Count > 0 ? dated.Min(r => r.Start).Date : today, d1 = dated.Count > 0 ? dated.Max(r => r.End).Date.AddDays(1) : today.AddDays(1);
            if (d1 <= d0) d1 = d0.AddDays(1);
            var totDays = (d1 - d0).Days;
            var zoom = ZoomFor(totDays);
            double ppd = CW / totDays;
            double X(DateTime d) => LBL + (d.Date - d0).TotalDays * ppd;

            double rowsAvail = PAGEH - HDR, RH; int per;
            var maxPerPage = Math.Max(1, (int)Math.Floor(rowsAvail / MINRH));
            if (rows.Count <= maxPerPage) { RH = rows.Count > 0 ? Math.Max(MINRH, Math.Min(24, Math.Floor(rowsAvail / rows.Count))) : 24; per = Math.Max(1, rows.Count); }
            else { RH = MINRH; per = maxPerPage; }
            var chunks = new List<List<int>>();
            for (int i = 0; i < rows.Count; i += per) chunks.Add(Enumerable.Range(i, Math.Min(per, rows.Count - i)).ToList());
            if (chunks.Count == 0) chunks.Add(new List<int>());
            var range = $"{d0:yyyy-MM-dd} to {d1.AddDays(-1):yyyy-MM-dd}";
            bool fine = zoom is "day" or "week";
            bool fineNum = ppd >= 12 && zoom != "week";

            var major = new List<(DateTime d, string label, bool minor)>();
            for (var d = d0; d < d1; d = d.AddDays(1))
            {
                bool first = d == d0;
                if (zoom == "day" && (d.Day == 1 || first)) major.Add((d, $"{Mon[d.Month - 1]} {d.Year}", false));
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
                sb.Append($"<text x='0' y='-8' font-size='12' fill='#000'><tspan font-weight='700'>{Esc(title)}</tspan> Project Schedule: {zoom}{(chunks.Count > 1 ? ", rows continued" : "")}</text>");
                sb.Append($"<text x='{F(W)}' y='-8' font-size='10' text-anchor='end' fill='#000'>{(chunks.Count > 1 ? $"Page {k + 1} of {chunks.Count} · " : "")}{range}</text>");
                double bodyH = HDR + ch.Count * RH;
                sb.Append($"<rect x='0' y='0' width='{F(W)}' height='{F(HDR)}' fill='#eef2f5'/><text x='6' y='26' font-weight='700' font-size='11' fill='#000'>Task</text>");
                if (fine)
                    for (var d = d0; d < d1; d = d.AddDays(1))
                    {
                        bool wk = d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                        if (wk) sb.Append($"<rect x='{F(X(d))}' y='{F(HDR)}' width='{F(ppd)}' height='{F(bodyH - HDR)}' fill='#f3f4f6'/>");
                        sb.Append($"<line x1='{F(X(d))}' x2='{F(X(d))}' y1='24' y2='{F(bodyH)}' stroke='#e4e8eb'/>");
                        if (fineNum) sb.Append($"<text x='{F(X(d) + 2)}' y='38' fill='#000'>{d.Day}</text>");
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
                sb.Append($"<line x1='{F(LBL)}' x2='{F(LBL)}' y1='0' y2='{F(bodyH)}' stroke='#9aa5b1'/>");
                sb.Append($"<clipPath id='gc{k}'><rect x='{F(LBL)}' y='{F(HDR)}' width='{F(CW)}' height='{F(bodyH - HDR)}'/></clipPath><g clip-path='url(#gc{k})'>");
                if (today >= d0 && today <= d1)
                    sb.Append($"<line x1='{F(X(today) + ppd / 2)}' x2='{F(X(today) + ppd / 2)}' y1='{F(HDR)}' y2='{F(bodyH)}' stroke='#FF5910' stroke-dasharray='4 3'/>");
                // dependency links
                for (int i = 0; i < ch.Count; i++)
                {
                    var r = rows[ch[i]];
                    foreach (var (p, type) in r.Preds)
                    {
                        if (!local.TryGetValue(p, out var pi)) continue;
                        var a = rows[p];
                        bool fsT = type is "FS" or "FF" or "" or null;
                        double x1 = fsT ? X(a.End.AddDays(1)) : X(a.Start), x2 = type is "FF" or "SF" ? X(r.End.AddDays(1)) : X(r.Start);
                        double y1 = Yr(pi) + RH / 2, y2 = Yr(i) + RH / 2;
                        sb.Append($"<path d='M{F(x1)} {F(y1)}H{F(x1 + 6)}V{F(y2)}H{F(x2)}' fill='none' stroke='#6b7785' stroke-width='1'/>");
                    }
                }
                for (int i = 0; i < ch.Count; i++)
                {
                    var r = rows[ch[i]];
                    if (r.Kind == "header") continue;
                    double bh = Math.Max(6, RH - 10), y = Yr(i) + (RH - bh) / 2;
                    double x0 = X(r.Start), w = Math.Max(3, X(r.End.AddDays(1)) - x0);
                    if (r.Kind == "phase")
                    {
                        sb.Append($"<rect x='{F(x0)}' y='{F(y + Math.Max(2, bh / 3))}' width='{F(w)}' height='{F(Math.Max(3, bh / 2))}' fill='{r.Color ?? "#000"}'/>");
                        continue;
                    }
                    var col = r.Color ?? StatusColor(r);
                    if (r.Kind == "milestone")
                    {
                        sb.Append($"<polygon points='{F(x0)},{F(y + bh / 2)} {F(x0 + bh / 2)},{F(y)} {F(x0 + bh)},{F(y + bh / 2)} {F(x0 + bh / 2)},{F(y + bh)}' fill='{col}'/>");
                        continue;
                    }
                    var stroke = r.Critical ? "#FF5910" : r.Late ? "#d64545" : "none";
                    sb.Append($"<rect x='{F(x0)}' y='{F(y)}' width='{F(w)}' height='{F(bh)}' rx='2' fill='{col}' stroke='{stroke}' stroke-width='1.5'/>");
                    if (r.Percent > 0)
                        sb.Append($"<rect x='{F(x0)}' y='{F(y + bh * 0.7)}' width='{F(w * Math.Min(100, r.Percent) / 100.0)}' height='{F(Math.Max(2, bh * 0.3))}' fill='#000' fill-opacity='.35'/>");
                }
                sb.Append("</g>");
                sb.Append($"<text x='0' y='{F(bodyH + 16)}' font-size='9' fill='#333'>Orange outline = critical path · red outline = late · dashed orange line = today{(fine ? " · shaded columns = weekends" : "")}</text>");
                sb.Append("</svg>");
                result.Add((sb.ToString(), W, H));
            }
            return result;
        }

        private static string Trunc(string s, int n) => s.Length <= n ? s : s[..n];
    }
}
