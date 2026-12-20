using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.ViewModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Color = System.Windows.Media.Color;
using Colors = QuestPDF.Helpers.Colors;

namespace HandyPaperForces.Views;

/// <summary>One row on the Gantt chart.</summary>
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
}

public partial class GanttChartControl : UserControl
{
    private double _dayWidth = 22;
    private const double RowHeight = 26;
    private const double LabelWidth = 220;
    private const double HeaderHeight = 34;

    private static readonly Brush Orange = Frozen(Color.FromRgb(0xFF, 0x59, 0x10));
    private static readonly Brush Red = Frozen(Color.FromRgb(0xB4, 0x23, 0x2D));
    private static readonly Brush Done = Frozen(Color.FromRgb(0x1F, 0x9D, 0x6B));
    private static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    public GanttChartControl()
    {
        InitializeComponent();
    }

    /// <summary>Project editor: draws the project's tasks (phases, milestones, progress, critical path).</summary>
    public void Render(IEnumerable<ProjectTaskViewModel> tasks) => RenderRows(GanttBuilder.FromTasks(tasks.ToList()));

    public void RenderRows(IList<GanttRow> rows, string emptyText = "No tasks yet. Use + Add task.")
    {
        RootCanvas.Children.Clear();
        var dated = rows.Where(r => r.Kind != "header").ToList();
        if (dated.Count == 0)
        {
            RootCanvas.Width = 300;
            RootCanvas.Height = 40;
            var empty = new TextBlock { Text = emptyText, Foreground = Res("MutedBrush"), FontStyle = FontStyles.Italic };
            Canvas.SetLeft(empty, 8);
            Canvas.SetTop(empty, 8);
            RootCanvas.Children.Add(empty);
            return;
        }

        var minDate = dated.Min(t => t.BaselineStart is DateTime b && b < t.Start ? b : t.Start).Date.AddDays(-1);
        var maxDate = dated.Max(t => t.BaselineEnd is DateTime b && b > t.End ? b : t.End).Date.AddDays(1);
        var totalDays = Math.Max(1, (maxDate - minDate).Days + 1);
        _dayWidth = totalDays > 240 ? 6 : totalDays > 120 ? 10 : totalDays > 60 ? 16 : 22;

        double bodyH = rows.Count * RowHeight;
        RootCanvas.Width = LabelWidth + totalDays * _dayWidth + 20;
        RootCanvas.Height = HeaderHeight + bodyH + 10;
        double X(DateTime d) => LabelWidth + (d.Date - minDate).Days * _dayWidth;

        var muted = Res("MutedBrush");
        var line = Res("LineBrush");

        // Non-working days shaded (when shop hours scheduling is on).
        if (ShopCalendar.Enabled && _dayWidth >= 10)
            for (int d = 0; d < totalDays; d++)
            {
                var day = minDate.AddDays(d);
                if (ShopCalendar.IsWorkDay(day)) continue;
                var shade = new Rectangle { Width = _dayWidth, Height = bodyH, Fill = line, Opacity = 0.35 };
                Canvas.SetLeft(shade, X(day));
                Canvas.SetTop(shade, HeaderHeight);
                RootCanvas.Children.Add(shade);
            }

        // Month labels on top, week ticks below.
        for (var m = new DateTime(minDate.Year, minDate.Month, 1); m <= maxDate; m = m.AddMonths(1))
        {
            var x = Math.Max(LabelWidth, X(m));
            Add(new TextBlock { Text = m.ToString("MMM yyyy"), FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = muted }, x + 2, 0);
        }
        for (int d = 0; d <= totalDays; d += 7)
        {
            var date = minDate.AddDays(d);
            Add(new TextBlock { Text = date.ToString("MM/dd"), FontSize = 9, Foreground = muted }, X(date) + 2, 16);
            RootCanvas.Children.Add(new Line { X1 = X(date), Y1 = HeaderHeight, X2 = X(date), Y2 = HeaderHeight + bodyH, Stroke = line, StrokeThickness = 1 });
        }

        var accent = Res("AccentBrush");
        for (int i = 0; i < rows.Count; i++)
        {
            var t = rows[i];
            var y = HeaderHeight + i * RowHeight;

            if (t.Kind == "header")
            {
                var band = new Rectangle { Width = RootCanvas.Width, Height = RowHeight, Fill = line, Opacity = 0.5 };
                Canvas.SetLeft(band, 0);
                Canvas.SetTop(band, y);
                RootCanvas.Children.Add(band);
                Add(new TextBlock { Text = t.Label, FontWeight = FontWeights.Bold, FontSize = 12, Width = RootCanvas.Width - 8 }, 6, y + 5);
                continue;
            }

            Add(new TextBlock
            {
                Text = t.Label, Width = LabelWidth - 10 - t.Indent * 14, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12,
                FontWeight = t.Kind == "phase" ? FontWeights.Bold : FontWeights.Normal, ToolTip = t.Label,
            }, 4 + t.Indent * 14, y + 5);

            // Baseline: thin grey bar under the task when the plan has moved.
            if (t.BaselineStart is DateTime bs && t.BaselineEnd is DateTime be && (bs.Date != t.Start.Date || be.Date != t.End.Date))
            {
                var bl = new Rectangle { Width = Math.Max(3, X(be) - X(bs) + _dayWidth), Height = 4, Fill = muted, Opacity = 0.6, ToolTip = $"Baseline: {bs:MM/dd/yyyy} - {be:MM/dd/yyyy}" };
                Canvas.SetLeft(bl, X(bs));
                Canvas.SetTop(bl, y + RowHeight - 5);
                RootCanvas.Children.Add(bl);
            }

            var outline = t.Late ? Red : t.Critical ? Orange : null;
            if (t.Kind == "milestone")
            {
                double cx = X(t.Start) + _dayWidth / 2, cy = y + RowHeight / 2, s = 8;
                var dia = new Polygon
                {
                    Points = new PointCollection { new(cx, cy - s), new(cx + s, cy), new(cx, cy + s), new(cx - s, cy) },
                    Fill = t.Percent >= 100 ? Done : Res("DarkBrush"), Stroke = outline, StrokeThickness = outline == null ? 0 : 2, ToolTip = t.Tip,
                };
                RootCanvas.Children.Add(dia);
                continue;
            }

            double bx = X(t.Start), bw = Math.Max(_dayWidth * 0.6, X(t.End) - X(t.Start) + _dayWidth - 2);
            if (t.Kind == "phase")
            {
                var ph = new Rectangle { Width = bw, Height = 7, Fill = Res("DarkBrush"), ToolTip = t.Tip };
                Canvas.SetLeft(ph, bx);
                Canvas.SetTop(ph, y + 8);
                RootCanvas.Children.Add(ph);
                foreach (var ex in new[] { bx, bx + bw - 5 })
                {
                    var cap = new Rectangle { Width = 5, Height = 13, Fill = Res("DarkBrush") };
                    Canvas.SetLeft(cap, ex);
                    Canvas.SetTop(cap, y + 8);
                    RootCanvas.Children.Add(cap);
                }
                continue;
            }

            var bar = new Rectangle
            {
                Width = bw, Height = RowHeight - 10, Fill = accent, Opacity = 0.85, RadiusX = 3, RadiusY = 3, ToolTip = t.Tip,
                Stroke = outline, StrokeThickness = outline == null ? 0 : 2,
            };
            Canvas.SetLeft(bar, bx);
            Canvas.SetTop(bar, y + 4);
            RootCanvas.Children.Add(bar);
            if (t.Percent > 0)
            {
                var prog = new Rectangle { Width = bw * Math.Min(100, t.Percent) / 100.0, Height = 5, Fill = Done, RadiusX = 2, RadiusY = 2, IsHitTestVisible = false };
                Canvas.SetLeft(prog, bx);
                Canvas.SetTop(prog, y + RowHeight - 11);
                RootCanvas.Children.Add(prog);
            }
        }

        // Today line
        if (DateTime.Today >= minDate && DateTime.Today <= maxDate)
            RootCanvas.Children.Add(new Line
            {
                X1 = X(DateTime.Today) + _dayWidth / 2, X2 = X(DateTime.Today) + _dayWidth / 2, Y1 = HeaderHeight - 4, Y2 = HeaderHeight + bodyH,
                Stroke = Orange, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 }, ToolTip = "Today",
            });
    }

    private void Add(UIElement e, double x, double y)
    {
        Canvas.SetLeft(e, x);
        Canvas.SetTop(e, y);
        RootCanvas.Children.Add(e);
    }

    private Brush Res(string key) => TryFindResource(key) as Brush ?? Brushes.SteelBlue;

    /// <summary>Saves the chart as a landscape PDF (scaled to fit the page width) and returns its path.</summary>
    public string ExportPdf(string title, string subtitle)
    {
        RootCanvas.UpdateLayout();
        int w = (int)Math.Ceiling(RootCanvas.Width), h = (int)Math.Ceiling(RootCanvas.Height);
        if (double.IsNaN(RootCanvas.Width) || w < 10) { w = 400; h = 60; }
        var rtb = new RenderTargetBitmap(w * 2, h * 2, 192, 192, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, w, h));
            dc.DrawRectangle(new VisualBrush(RootCanvas) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h));
        }
        rtb.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var ms = new MemoryStream();
        enc.Save(ms);
        var png = ms.ToArray();

        QuestPDF.Settings.License = LicenseType.Community;
        var safe = string.Concat(title.Select(c => char.IsLetterOrDigit(c) ? c : '-'));
        var path = System.IO.Path.Combine(AppDbContext.PdfFolder, $"Gantt-{safe}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
        QuestPDF.Fluent.Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.Letter.Landscape());
            page.Margin(24);
            page.Header().Column(c =>
            {
                c.Item().Text(title).FontSize(16).Bold().FontColor("#0038A8");
                c.Item().Text(subtitle).FontSize(9).FontColor(Colors.Grey.Darken1);
                c.Item().PaddingTop(4).LineHorizontal(2).LineColor("#FF5910");
            });
            page.Content().PaddingTop(8).Image(png).FitArea();
            page.Footer().Text("Orange outline = critical path · red outline = late · dashed orange line = today · grey line = baseline").FontSize(8).FontColor(Colors.Grey.Darken1);
        })).GeneratePdf(path);
        return path;
    }

    /// <summary>Sends the chart to a printer (scaled to fit the page).</summary>
    public void Print(string title)
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true) return;
        var w = RootCanvas.Width; var h = RootCanvas.Height;
        if (double.IsNaN(w) || double.IsNaN(h) || w <= 0 || h <= 0) return;
        var scale = Math.Min(dlg.PrintableAreaWidth / w, dlg.PrintableAreaHeight / h);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(Math.Min(1, scale), Math.Min(1, scale)));
            dc.DrawRectangle(new VisualBrush(RootCanvas) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h));
        }
        dlg.PrintVisual(visual, title);
    }
}

/// <summary>Builds Gantt rows from project tasks, and works out the critical path.</summary>
public static class GanttBuilder
{
    public static List<GanttRow> FromTasks(List<ProjectTaskViewModel> tasks)
    {
        var crit = CriticalSet(tasks);
        var rows = new List<GanttRow>();
        var phases = tasks.Where(t => t.IsPhase).ToList();
        var children = tasks.Where(t => !t.IsPhase && t.Phase != null && phases.Contains(t.Phase)).ToHashSet();
        foreach (var t in tasks.Where(t => !t.IsPhase && !children.Contains(t)).Concat(phases).OrderBy(t => t.StartDate).ThenBy(t => t.IsPhase ? 0 : 1))
        {
            rows.Add(Row(t, crit, 0));
            if (t.IsPhase)
                foreach (var c in tasks.Where(c => children.Contains(c) && c.Phase == t).OrderBy(c => c.StartDate))
                    rows.Add(Row(c, crit, 1));
        }
        return rows;
    }

    public static GanttRow Row(ProjectTaskViewModel t, HashSet<ProjectTaskViewModel> crit, int indent) => new()
    {
        Label = t.Name, Start = t.StartDate, End = t.EndDate, Indent = indent,
        Kind = t.IsPhase ? "phase" : t.IsMilestone ? "milestone" : "task",
        Percent = t.PercentComplete, Critical = crit.Contains(t), Late = t.IsLate,
        BaselineStart = t.BaselineStart, BaselineEnd = t.BaselineEnd,
        Tip = $"{t.Name}\n{t.StartDate:MM/dd/yyyy} - {t.EndDate:MM/dd/yyyy} ({t.DurationDays}d) · {t.PercentComplete}% · {t.Status}" +
              (string.IsNullOrWhiteSpace(t.Owner) ? "" : $"\nOwner: {t.Owner}"),
    };

    /// <summary>Critical path: the chain of tasks (following "depends on") that ends on the last finish
    /// date. Anything that finishes on the project's last day is critical, and so is each task it waits on.
    /// A task's own "critical path marker" setting overrides the calculation.</summary>
    public static HashSet<ProjectTaskViewModel> CriticalSet(List<ProjectTaskViewModel> tasks)
    {
        var set = new HashSet<ProjectTaskViewModel>();
        var work = tasks.Where(t => !t.IsPhase).ToList();
        if (work.Count > 0)
        {
            var end = work.Max(t => t.EndDate);
            foreach (var t in work.Where(t => t.EndDate == end))
            {
                var cur = t;
                var guard = 0;
                while (cur != null && guard++ < 500 && set.Add(cur))
                {
                    var c = cur;   // the dependency that drives this task's start
                    cur = c.Deps.OrderByDescending(d => HandyPaperForces.Models.ProjectTask.Bound(d.Task.StartDate, d.Task.EndDate, d.Type, d.Lag, c.DurationDays))
                        .FirstOrDefault()?.Task;
                }
            }
        }
        foreach (var t in tasks)
        {
            if (t.CriticalOverride == true) set.Add(t);
            if (t.CriticalOverride == false || t.IsPhase) set.Remove(t);
        }
        return set;
    }
}
