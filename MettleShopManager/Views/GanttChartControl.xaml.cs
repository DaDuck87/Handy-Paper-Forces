using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Color = System.Windows.Media.Color;
using Colors = QuestPDF.Helpers.Colors;

namespace MettleShopManager.Views;

/// <summary>One row on the Gantt chart.</summary>

public partial class GanttChartControl : UserControl
{
    private double _dayWidth = 22;
    private const double RowHeight = 26;
    private const double LabelWidth = 200;
    private const double HeaderHeight = 34;

    private static readonly Brush Orange = Frozen(Color.FromRgb(0xFF, 0x59, 0x10));
    private static readonly Brush Red = Frozen(Color.FromRgb(0xB4, 0x23, 0x2D));
    private static readonly Brush Done = Frozen(Color.FromRgb(0x1F, 0x9D, 0x6B));
    private static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    public GanttChartControl()
    {
        InitializeComponent();
        // In fit mode, draw again when the chart's width changes so it keeps fitting.
        SizeChanged += (_, e) =>
        {
            if (!FitToView || ScaleBox.SelectedIndex != 0 || Math.Abs(e.NewSize.Width - _fitWidthUsed) < 8 || _lastRows == null) return;
            _fitWidthUsed = e.NewSize.Width;
            RenderRows(_lastRows, _emptyText);
        };
    }

    /// <summary>Project editor: draws the project's tasks (phases, milestones, progress, critical path).</summary>
    public void Render(IEnumerable<ProjectTaskViewModel> tasks) => RenderRows(GanttBuilder.FromTasks(tasks.ToList()));

    public void RenderRows(IList<GanttRow> rows, string emptyText = "No tasks yet. Use + Add task.")
    {
        _lastRows = rows;
        _emptyText = emptyText;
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

        var starts = dated.Select(t => t.BaselineStart is DateTime b && b < t.Start ? b : t.Start)
            .Concat(dated.SelectMany(t => t.Segments.Select(g => g.Start))).ToList();
        var ends = dated.Select(t => t.BaselineEnd is DateTime b && b > t.End ? b : t.End)
            .Concat(dated.SelectMany(t => t.Segments.Select(g => g.End))).ToList();
        var minDate = starts.Min().Date.AddDays(-1);
        var maxDate = ends.Max().Date.AddDays(1);
        var totalDays = Math.Max(1, (maxDate - minDate).Days + 1);
        _hourScale = (ScaleBox?.SelectedIndex ?? 0) == 5;
        _dayWidth = (ScaleBox?.SelectedIndex ?? 0) switch
        {
            1 => 40, 2 => 16, 3 => 5, 4 => 2,   // old Day / Week / Month / Quarter scales (pixels per day)
            5 => 288,                           // Hour: 12 px per hour
            _ => FitToView && FitWidth() > LabelWidth + 100
                    ? Math.Max(1.5, (FitWidth() - LabelWidth - 130) / totalDays)          // the whole schedule fits the width
                    : totalDays > 240 ? 6 : totalDays > 120 ? 10 : totalDays > 60 ? 16 : 22,
        };
        _minDate = minDate;

        double bodyH = rows.Count * RowHeight;
        RootCanvas.Width = LabelWidth + totalDays * _dayWidth + 126;   // room for the last task's name beside its bar
        RootCanvas.Height = HeaderHeight + bodyH + 10;
        double X(DateTime d) => LabelWidth + (d.Date - minDate).Days * _dayWidth;
        double XT(DateTime t) => LabelWidth + (t - minDate).TotalDays * _dayWidth;   // exact (time of day counts)
        _rowsDrawn = rows;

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
        // Labels never overlap: a month too narrow for its name gets a short one, and a label that
        // would run into the one before it is left off.
        double lastRight = double.MinValue;
        for (var m = new DateTime(minDate.Year, minDate.Month, 1); m <= maxDate; m = m.AddMonths(1))
        {
            var x = Math.Max(LabelWidth, X(m));
            var monthEnd = Math.Min(X(m.AddMonths(1)), X(maxDate.AddDays(1)));
            var room = monthEnd - x;
            var text = room >= 58 ? m.ToString("MMM yyyy") : room >= 30 ? m.ToString("MMM yy") : room >= 22 ? m.ToString("MMM") : "";
            if (text.Length == 0 || x + 2 < lastRight + 6) continue;
            Add(new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = muted }, x + 2, 0);
            lastRight = x + 2 + text.Length * 6.5;
        }
        if (_hourScale)
            for (int d = 0; d < totalDays; d++)
            {
                var day = minDate.AddDays(d);
                Add(new TextBlock { Text = day.ToString("ddd MM/dd"), FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = muted }, X(day) + 2, 12);
                for (int h = 0; h < 24; h += 2)
                {
                    var hx = X(day) + h * _dayWidth / 24;
                    if (h > 0) Add(new TextBlock { Text = h.ToString(), FontSize = 8, Foreground = muted }, hx + 1, 23);
                    RootCanvas.Children.Add(new Line { X1 = hx, Y1 = HeaderHeight, X2 = hx, Y2 = HeaderHeight + bodyH, Stroke = line, StrokeThickness = h == 0 ? 1 : 0.4 });
                }
                // Shop hours band
                var open = new Rectangle { Width = (ShopCalendar.CloseOn(day) - ShopCalendar.OpenOn(day)).TotalHours * _dayWidth / 24, Height = bodyH, Fill = Res("AccentBrush"), Opacity = ShopCalendar.IsWorkDay(day) ? 0.05 : 0 };
                Canvas.SetLeft(open, X(day) + ShopCalendar.OpenOn(day).TotalHours * _dayWidth / 24);
                Canvas.SetTop(open, HeaderHeight);
                RootCanvas.Children.Add(open);
            }
        else
        for (int d = 0; d <= totalDays; d += 7)
        {
            var date = minDate.AddDays(d);
            if (7 * _dayWidth >= 34 || d % (7 * (int)Math.Ceiling(34 / (7 * _dayWidth))) == 0)
                Add(new TextBlock { Text = date.ToString("MM/dd"), FontSize = 9, Foreground = muted }, X(date) + 2, 16);
            RootCanvas.Children.Add(new Line { X1 = X(date), Y1 = HeaderHeight, X2 = X(date), Y2 = HeaderHeight + bodyH, Stroke = line, StrokeThickness = 1 });
        }

        var accent = Res("AccentBrush");
        var rowStart = Enumerable.Repeat(double.NaN, rows.Count).ToArray();
        var rowEnd = Enumerable.Repeat(double.NaN, rows.Count).ToArray();
        var segS = new Dictionary<(int, string), double>();
        var segE = new Dictionary<(int, string), double>();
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
                var head = new TextBlock { Text = t.Label, FontWeight = FontWeights.Bold, FontSize = 11, Width = RootCanvas.Width - 8, Background = Brushes.Transparent };
                if (RowDoubleClicked != null)
                {
                    var headRow = t;
                    head.Cursor = System.Windows.Input.Cursors.Hand;
                    head.ToolTip = "Double-click to open this project";
                    head.MouseLeftButtonDown += (_, me) => { if (me.ClickCount == 2) { me.Handled = true; RowDoubleClicked?.Invoke(headRow); } };
                }
                Add(head, 6, y + 5);
                continue;
            }

            var lbl = new TextBlock
            {
                Text = t.Label, Width = LabelWidth - 10 - t.Indent * 14, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 11,
                FontWeight = t.Kind == "phase" ? FontWeights.Bold : FontWeights.Normal, ToolTip = AllowEditing && AllowRowReorder && t.Source != null ? t.Label + "\n(drag up or down to reorder)" : t.Label,
                Background = Brushes.Transparent,
            };
            if (AllowEditing && AllowRowReorder && t.Source is ProjectTaskViewModel)
            {
                var rowIndex = i;
                lbl.Cursor = System.Windows.Input.Cursors.SizeNS;
                lbl.MouseLeftButtonDown += (_, me) => BeginDrag(me, "row", rowIndex, lbl);
            }
            else if (RowDoubleClicked != null)
            {
                var lblRow = t;
                lbl.MouseLeftButtonDown += (_, me) => { if (me.ClickCount == 2) { me.Handled = true; RowDoubleClicked?.Invoke(lblRow); } };
            }
            Add(lbl, 4 + t.Indent * 14, y + 5);

            // Several bars on one row: a task split over days, or the all-projects "same task" view.
            // Several projects stacked on one row (all-projects chart): each project's task in its own
            // color, one block per working day with end marks, dots over the time not worked.
            if (t.Stacked)
            {
                double smid = y + RowHeight / 2;
                foreach (var sgrp in t.Segments.GroupBy(g => g.Group!))
                {
                    var parts = sgrp.OrderBy(g => g.Start).ToList();
                    var brush = Hex(parts[0].Color) ?? accent;
                    double x0 = XT(parts[0].Start), x1 = XT(parts.Max(g => g.End));
                    segS[(i, sgrp.Key)] = x0; segE[(i, sgrp.Key)] = x1;
                    var hit = new Canvas { Width = Math.Max(4, x1 - x0), Height = RowHeight, Background = Brushes.Transparent, ToolTip = parts[0].Tip, Cursor = System.Windows.Input.Cursors.Hand };
                    if (parts.All(g => g.Phase))
                    {
                        var bar = new Rectangle { Width = Math.Max(4, x1 - x0), Height = 8, Fill = brush, IsHitTestVisible = false };
                        Canvas.SetTop(bar, RowHeight / 2 - 4);
                        hit.Children.Add(bar);
                    }
                    else
                    {
                        double sprev = double.NaN;
                        foreach (var g in parts)
                        {
                            double px = XT(g.Start) - x0, pw = Math.Max(2, XT(g.End) - XT(g.Start));
                            if (!double.IsNaN(sprev) && px > sprev + 1)
                                hit.Children.Add(new Line
                                {
                                    X1 = sprev + 1, X2 = px - 1, Y1 = RowHeight / 2, Y2 = RowHeight / 2, Stroke = brush, StrokeThickness = 2,
                                    StrokeDashArray = new DoubleCollection { 0.1, 2.6 }, StrokeDashCap = PenLineCap.Round,
                                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false,
                                });
                            var body = new Rectangle { Width = pw, Height = 8, Fill = brush, Opacity = 0.9, IsHitTestVisible = false };
                            Canvas.SetLeft(body, px); Canvas.SetTop(body, RowHeight / 2 - 4);
                            hit.Children.Add(body);
                            foreach (var cx in new[] { px, px + pw - 3 })
                            {
                                var cap = new Rectangle { Width = 3, Height = 14, Fill = brush, RadiusX = 1.5, RadiusY = 1.5, IsHitTestVisible = false };
                                Canvas.SetLeft(cap, cx); Canvas.SetTop(cap, RowHeight / 2 - 7);
                                hit.Children.Add(cap);
                            }
                            sprev = px + pw;
                        }
                    }
                    var tag = parts[0].Tag;
                    hit.MouseLeftButtonUp += (_, me) => { me.Handled = true; SegmentClicked?.Invoke(tag); };
                    Canvas.SetLeft(hit, x0); Canvas.SetTop(hit, y);
                    RootCanvas.Children.Add(hit);
                }
                continue;
            }

            if (t.Segments.Count > 0 && t.Source is not ProjectTaskViewModel)
            {
                bool split = false;
                double prevRight = double.NaN;
                foreach (var g in t.Segments.OrderBy(g => g.Start))
                {
                    double sx, sw;
                    // A split task's parts are drawn at their exact times, so the time between them shows.
                    if (split) { sx = XT(g.Start); sw = Math.Max(3, XT(g.End) - sx); }
                    else { sx = X(g.Start); sw = Math.Max(_dayWidth * 0.6, X(g.End) - X(g.Start) + _dayWidth - 2); }
                    // Dotted line (....) over the time between the parts of a split task.
                    if (split && !double.IsNaN(prevRight) && sx > prevRight + 1)
                        RootCanvas.Children.Add(new Line
                        {
                            X1 = prevRight + 1, X2 = sx - 1, Y1 = y + RowHeight / 2, Y2 = y + RowHeight / 2,
                            Stroke = Res("DarkBrush"), StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 0.1, 2.5 },
                            StrokeDashCap = PenLineCap.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                            ToolTip = "Not being worked between these parts",
                        });
                    var fill = split ? (Hex(g.Color) ?? StatusBrush(t) ?? accent) : (Hex(g.Color) ?? accent);
                    var seg = new Rectangle { Width = sw, Height = RowHeight - 6, Fill = fill, Opacity = 0.85, RadiusX = 3, RadiusY = 3, ToolTip = g.Tip, Stroke = t.Critical && split ? Orange : null, StrokeThickness = t.Critical && split ? 1.5 : 0 };
                    Canvas.SetLeft(seg, sx);
                    Canvas.SetTop(seg, y + 3);
                    if (split && BarClicked != null)
                    {
                        var clickRow = t;
                        seg.Cursor = System.Windows.Input.Cursors.Hand;
                        seg.MouseLeftButtonUp += (_, me) => { me.Handled = true; BarClicked?.Invoke(clickRow); };
                    }
                    RootCanvas.Children.Add(seg);
                    prevRight = sx + sw;
                }
                continue;
            }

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
                double cx = X(t.Start) + _dayWidth / 2, cy = y + RowHeight / 2, s = 7;
                var dia = new Polygon
                {
                    Points = new PointCollection { new(cx, cy - s), new(cx + s, cy), new(cx, cy + s), new(cx - s, cy) },
                    Fill = t.Percent >= 100 ? Done : Res("BrandBrush"), Stroke = outline, StrokeThickness = outline == null ? 0 : 2, ToolTip = t.Tip,
                };
                RootCanvas.Children.Add(dia);
                rowStart[i] = cx - s; rowEnd[i] = cx + s;
                if (AllowEditing && t.Source is ProjectTaskViewModel)
                {
                    var rowIndex = i;
                    dia.Cursor = System.Windows.Input.Cursors.SizeWE;
                    dia.MouseLeftButtonDown += (_, me) => BeginDrag(me, "move", rowIndex, dia);
                }
                continue;
            }

            double bx = X(t.Start), bw = Math.Max(_dayWidth * 0.6, X(t.End) - X(t.Start) + _dayWidth - 2);
            if (t.StartAt is DateTime sa && t.EndAt is DateTime ea)
            {
                bx = XT(sa);
                bw = Math.Max(4, XT(ea) - XT(sa));
            }
            else if (_hourScale)
            {
                bx = XT(t.Start.Date + ShopCalendar.OpenOn(t.Start));
                bw = Math.Max(4, XT(t.End.Date + ShopCalendar.CloseOn(t.End)) - bx);
            }
            if (t.Kind == "phase")
            {
                var phFill = Hex(t.Color) ?? Res("BrandBrush");
                var ph = new Rectangle { Width = bw, Height = 6, Fill = phFill, ToolTip = t.Tip };
                Canvas.SetLeft(ph, bx);
                Canvas.SetTop(ph, y + 10);
                RootCanvas.Children.Add(ph);
                foreach (var ex in new[] { bx, bx + bw - 5 })
                {
                    var cap = new Rectangle { Width = 5, Height = 13, Fill = phFill };
                    Canvas.SetLeft(cap, ex);
                    Canvas.SetTop(cap, y + 8);
                    RootCanvas.Children.Add(cap);
                }
                continue;
            }

            // Old-style task bar: one short block per working day for the hours actually worked, with
            // end caps, and a dotted line (....) over nights, weekends, days off and gaps between parts.
            var pieces = t.WorkPieces();
            if (pieces.Count > 0)
            {
                bx = XT(pieces[0].S);
                bw = Math.Max(4, XT(pieces[^1].E) - bx);
            }
            rowStart[i] = bx; rowEnd[i] = bx + bw;
            var fillBrush = Hex(t.Color) ?? StatusBrush(t) ?? Res("MutedBrush");
            var capBrush = t.Late ? Red : t.Critical ? Orange : fillBrush;
            var grp = new Canvas { Width = bw, Height = RowHeight, Background = Brushes.Transparent, ToolTip = t.Tip };
            double mid = RowHeight / 2;
            double prevR = double.NaN;
            foreach (var (ps, pe) in pieces.Count > 0 ? pieces : new List<(DateTime S, DateTime E)> { (t.Start, t.End) })
            {
                double px = XT(ps) - bx, pw = Math.Max(2, XT(pe) - XT(ps));
                if (pieces.Count == 0) { px = 0; pw = bw; }
                if (!double.IsNaN(prevR) && px > prevR + 1)
                    grp.Children.Add(new Line
                    {
                        X1 = prevR + 1, X2 = px - 1, Y1 = mid, Y2 = mid, Stroke = muted, StrokeThickness = 2,
                        StrokeDashArray = new DoubleCollection { 0.1, 2.6 }, StrokeDashCap = PenLineCap.Round,
                        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false,
                    });
                var body = new Rectangle { Width = pw, Height = 8, Fill = fillBrush, Opacity = 0.9, IsHitTestVisible = false };
                Canvas.SetLeft(body, px); Canvas.SetTop(body, mid - 4);
                grp.Children.Add(body);
                foreach (var cx in new[] { px, px + pw - 3 })
                {
                    var cap = new Rectangle { Width = 3, Height = 14, Fill = capBrush, RadiusX = 1.5, RadiusY = 1.5, IsHitTestVisible = false };
                    Canvas.SetLeft(cap, cx); Canvas.SetTop(cap, mid - 7);
                    grp.Children.Add(cap);
                }
                prevR = px + pw;
            }
            if (t.Percent > 0)
            {
                var prog = new Rectangle { Width = bw * Math.Min(100, t.Percent) / 100.0, Height = 3, Fill = Done, IsHitTestVisible = false };
                Canvas.SetLeft(prog, 0); Canvas.SetTop(prog, mid + 6);
                grp.Children.Add(prog);
            }
            Canvas.SetLeft(grp, bx);
            Canvas.SetTop(grp, y);
            RootCanvas.Children.Add(grp);
            // Name next to the bar, like the old chart.
            Add(new TextBlock { Text = t.Label, FontSize = 11, Foreground = muted, IsHitTestVisible = false }, bx + bw + 5, y + mid - 8);
            if (AllowEditing && t.Source is ProjectTaskViewModel task0 && !task0.IsSplit)
            {
                var rowIndex = i;
                grp.Cursor = System.Windows.Input.Cursors.SizeAll;
                grp.ToolTip = t.Tip + "\n(click for details · drag to move · drag the right end to change the length)";
                grp.MouseMove += (_, me) => { if (_drag == null) grp.Cursor = me.GetPosition(grp).X > grp.Width - 7 ? System.Windows.Input.Cursors.SizeWE : System.Windows.Input.Cursors.SizeAll; };
                grp.MouseLeftButtonDown += (_, me) => BeginDrag(me, me.GetPosition(grp).X > grp.Width - 7 ? "resize" : "move", rowIndex, grp);
            }
            else if (t.Source is ProjectTaskViewModel && BarClicked != null)
            {
                var clickRow = t;
                grp.Cursor = System.Windows.Input.Cursors.Hand;
                grp.ToolTip = t.Tip + "\n(click for details)";
                grp.MouseLeftButtonUp += (_, me) => { me.Handled = true; BarClicked?.Invoke(clickRow); };
            }
        }

        // Links between stacked bars (each project's own task chain), same grey elbow lines.
        for (int i = 0; i < rows.Count; i++)
            foreach (var (p, from, to, type) in rows[i].SegPreds)
            {
                if (!segE.TryGetValue((p, from), out var pe) || !segS.TryGetValue((i, to), out var ts)) continue;
                double x1 = type is "SS" or "SF" ? segS[(p, from)] : pe, x2 = type is "FF" or "SF" ? segE[(i, to)] : ts;
                double y1 = HeaderHeight + p * RowHeight + RowHeight / 2, y2 = HeaderHeight + i * RowHeight + RowHeight / 2;
                RootCanvas.Children.Add(new Polyline
                {
                    Points = x2 >= x1 + 8
                        ? new PointCollection { new(x1, y1), new(x1 + 4, y1), new(x1 + 4, y2), new(x2 - 1, y2) }
                        : new PointCollection { new(x1, y1), new(x1 + 4, y1), new(x1 + 4, y2 - (y2 > y1 ? 7 : -7)), new(x2 - 6, y2 - (y2 > y1 ? 7 : -7)), new(x2 - 6, y2), new(x2 - 1, y2) },
                    Stroke = Res("MutedBrush"), StrokeThickness = 1, Opacity = 0.8, IsHitTestVisible = false,
                });
                RootCanvas.Children.Add(new Polygon { Points = new PointCollection { new(x2, y2), new(x2 - 5, y2 - 3), new(x2 - 5, y2 + 3) }, Fill = Res("MutedBrush"), Opacity = 0.8, IsHitTestVisible = false });
            }

        // Dependency lines: from the end of the task waited on, down to the start of the task that waits.
        for (int i = 0; i < rows.Count; i++)
            foreach (var (p, type) in rows[i].Preds)
            {
                if (p < 0 || p >= rows.Count || double.IsNaN(rowEnd[p]) || double.IsNaN(rowStart[i])) continue;
                double x1 = type is "SS" or "SF" ? rowStart[p] : rowEnd[p];
                double x2 = type is "FF" or "SF" ? rowEnd[i] : rowStart[i];
                double y1 = HeaderHeight + p * RowHeight + RowHeight / 2, y2 = HeaderHeight + i * RowHeight + RowHeight / 2;
                double down = y2 > y1 ? -7 : 7;
                var path = new Polyline
                {
                    Points = new PointCollection { new(x1, y1), new(x1 + 4, y1), new(x1 + 4, y2 + down), new(x1 + 4, y2), new(x2 - 1, y2) },
                    Stroke = muted, StrokeThickness = 1, Opacity = 0.8, IsHitTestVisible = false,
                };
                if (x2 < x1 + 8) path.Points = new PointCollection { new(x1, y1), new(x1 + 4, y1), new(x1 + 4, y2 - (y2 > y1 ? 7 : -7)), new(x2 - 6, y2 - (y2 > y1 ? 7 : -7)), new(x2 - 6, y2), new(x2 - 1, y2) };
                RootCanvas.Children.Add(path);
                RootCanvas.Children.Add(new Polygon
                {
                    Points = new PointCollection { new(x2, y2), new(x2 - 5, y2 - 3), new(x2 - 5, y2 + 3) },
                    Fill = muted, Opacity = 0.8, IsHitTestVisible = false,
                });
            }

        // Today line
        if (DateTime.Today >= minDate && DateTime.Today <= maxDate)
            RootCanvas.Children.Add(new Line
            {
                X1 = _hourScale ? XT(DateTime.Now) : X(DateTime.Today) + _dayWidth / 2, X2 = _hourScale ? XT(DateTime.Now) : X(DateTime.Today) + _dayWidth / 2, Y1 = HeaderHeight - 4, Y2 = HeaderHeight + bodyH,
                Stroke = Orange, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 }, ToolTip = "Today",
            });
    }

    private void Add(UIElement e, double x, double y)
    {
        Canvas.SetLeft(e, x);
        Canvas.SetTop(e, y);
        RootCanvas.Children.Add(e);
    }

    /// <summary>Old app's bar colors by status: grey not started, blue in progress, green complete, red blocked.</summary>
    private static Brush? StatusBrush(GanttRow t)
    {
        if (string.IsNullOrEmpty(t.Status) && t.Percent == 0) return null;
        var s = t.Status.ToLowerInvariant();
        return Hex(t.Percent >= 100 || s is "complete" or "completed" or "done" ? "#2E9E5B" : s == "blocked" ? "#D64545"
            : s == "in progress" || t.Percent > 0 ? "#0038A8" : "#8A97A8");
    }

    private static Brush? Hex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        try { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; } catch { return null; }
    }

    private Brush Res(string key) => TryFindResource(key) as Brush ?? Brushes.SteelBlue;

    /// <summary>Project editor: bars can be dragged to move or resize tasks, and names dragged to reorder rows.</summary>
    public bool AllowEditing { get; set; }
    /// <summary>Raised after a drag changed tasks (the editor reschedules and redraws).</summary>
    public event Action? TasksEdited;

    /// <summary>"Fit all" fills the chart's width exactly and the chart grows to show every row, so it
    /// needs no scroll bars (used on the project page).</summary>
    public bool FitToView
    {
        get => _fit;
        set
        {
            _fit = value;
            if (Scroller != null) Scroller.VerticalScrollBarVisibility = value ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        }
    }
    private bool _fit;
    private double _fitWidthUsed;
    private double FitWidth() => Scroller?.ActualWidth > 0 ? Scroller.ActualWidth : ActualWidth - 4;
    /// <summary>Rows can be dragged up and down to reorder them (off in the all-projects chart).</summary>
    public bool AllowRowReorder { get; set; } = true;
    /// <summary>Raised when a row's name, header or bar is double-clicked.</summary>
    public event Action<GanttRow>? RowDoubleClicked;
    /// <summary>Raised when a task's bar is clicked without being dragged (open its details).</summary>
    public event Action<GanttRow>? BarClicked;
    /// <summary>Raised when a stacked bar (all-projects chart) is clicked, with that bar's Tag (its project).</summary>
    public event Action<object?>? SegmentClicked;

    private bool _hourScale;
    private IList<GanttRow> _rowsDrawn = new List<GanttRow>();
    private class DragState { public string Mode = ""; public int Row; public Point From; public FrameworkElement El = null!; public double Left; public double Top; public double Width; }
    private DragState? _drag;

    private void BeginDrag(System.Windows.Input.MouseButtonEventArgs e, string mode, int row, FrameworkElement el)
    {
        if (e.ClickCount > 1)
        {
            if (RowDoubleClicked != null && row < _rowsDrawn.Count) { e.Handled = true; RowDoubleClicked(_rowsDrawn[row]); }
            return;
        }
        _drag = new DragState
        {
            Mode = mode, Row = row, From = e.GetPosition(RootCanvas), El = el,
            Left = Canvas.GetLeft(el), Top = Canvas.GetTop(el), Width = el.ActualWidth > 0 ? el.ActualWidth : el.Width,
        };
        if (double.IsNaN(_drag.Left)) _drag.Left = 0;
        if (double.IsNaN(_drag.Top)) _drag.Top = 0;
        RootCanvas.CaptureMouse();
        RootCanvas.MouseMove += OnDragMove;
        RootCanvas.MouseLeftButtonUp += OnDragEnd;
        e.Handled = true;
    }

    private void OnDragMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_drag == null) return;
        var p = e.GetPosition(RootCanvas);
        double dx = p.X - _drag.From.X, dy = p.Y - _drag.From.Y;
        switch (_drag.Mode)
        {
            case "move": Canvas.SetLeft(_drag.El, _drag.Left + dx); break;
            case "resize": _drag.El.Width = Math.Max(4, _drag.Width + dx); break;
            case "row": Canvas.SetTop(_drag.El, _drag.Top + dy); _drag.El.Opacity = 0.6; break;
        }
    }

    private void OnDragEnd(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        RootCanvas.MouseMove -= OnDragMove;
        RootCanvas.MouseLeftButtonUp -= OnDragEnd;
        RootCanvas.ReleaseMouseCapture();
        var d = _drag;
        _drag = null;
        if (d == null || d.Row >= _rowsDrawn.Count || _rowsDrawn[d.Row].Source is not ProjectTaskViewModel task) return;
        var p = e.GetPosition(RootCanvas);
        double dx = p.X - d.From.X, dy = p.Y - d.From.Y;
        bool changed = false;
        if (d.Mode == "row")
        {
            var target = (int)Math.Round(d.Row + dy / RowHeight);
            target = Math.Clamp(target, 0, _rowsDrawn.Count - 1);
            if (target != d.Row)
            {
                var order = _rowsDrawn.Select(r => r.Source).OfType<ProjectTaskViewModel>().ToList();
                order.Remove(task);
                var targetTask = _rowsDrawn[target].Source as ProjectTaskViewModel;
                var at = targetTask == null ? order.Count : order.IndexOf(targetTask);
                if (at < 0) at = order.Count;
                if (target > d.Row) at++;
                order.Insert(Math.Min(at, order.Count), task);
                for (int k = 0; k < order.Count; k++) order[k].SortOrder = k + 1;
                changed = true;
            }
        }
        else if (Math.Abs(dx) >= 3)
        {
            var hourly = task.IsHourly;
            // Hour scale (or hour tasks): steps of half an hour; otherwise whole days.
            double days = dx / _dayWidth;
            if (d.Mode == "move")
            {
                if (hourly && (_hourScale || Math.Abs(days) < 1))
                {
                    var hrs = Math.Round(days * 24 * 2) / 2;
                    if (hrs != 0) { ShiftTask(task, TimeSpan.FromHours(hrs)); changed = true; }
                }
                else
                {
                    var whole = (int)Math.Round(days);
                    if (whole != 0) { ShiftTask(task, TimeSpan.FromDays(whole)); changed = true; }
                }
            }
            else if (!task.IsMilestone && !task.IsPhase)
            {
                if (hourly || _hourScale)
                {
                    var addH = (decimal)(Math.Round(days * (_hourScale ? 24 : (double)ShopCalendar.HoursPerDay) * 2) / 2);
                    var baseH = hourly ? task.DurationHours : task.DurationDays * ShopCalendar.HoursPerDay;
                    var newH = Math.Max(0.5m, baseH + addH);
                    if (newH != baseH)
                    {
                        if (!hourly) task.StartDate = task.StartDate.Date + ShopCalendar.Open;
                        task.DurationHours = newH;
                        task.DurationDays = MettleShopManager.Models.ProjectTask.DaysFor(task.StartDate, newH);
                        changed = true;
                    }
                }
                else
                {
                    var newEnd = task.EndDate.AddDays(Math.Round(days));
                    var n = newEnd < task.StartDate.Date ? 1 : ShopCalendar.WorkDaysSpanned(task.StartDate, newEnd);
                    if (n != task.DurationDays) { task.DurationDays = Math.Max(1, n); changed = true; }
                }
            }
        }
        if (changed)
        {
            MettleShopManager.Services.UnsavedChangesGuard.MarkDirty(this);
            TasksEdited?.Invoke();
        }
        else
        {
            RenderRows(_lastRows, _emptyText);
            // A click on a bar (no drag): open that task's details.
            if (d.Mode != "row" && Math.Abs(dx) < 3 && Math.Abs(dy) < 3 && d.Row < _rowsDrawn.Count)
                BarClicked?.Invoke(_rowsDrawn[d.Row]);
        }
    }

    /// <summary>Moves a task to a new start. Its links only set the earliest it may start, so a task
    /// dragged too early snaps back to that day when the schedule is worked out.</summary>
    private static void ShiftTask(ProjectTaskViewModel t, TimeSpan by)
    {
        var ns = t.StartDate + by;
        t.StartDate = t.IsHourly ? ns : ShopCalendar.NextWorkDay(ns.Date);
        if (!t.IsPhase) t.LockedDate = true;   // dragged into place: the shop planner keeps it there
    }

    private IList<GanttRow> _lastRows = new List<GanttRow>();
    private string _emptyText = "No tasks yet. Use + Add task.";
    private DateTime _minDate = DateTime.Today;

    private void Scale_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RenderRows(_lastRows, _emptyText);
    }

    private void Today_Click(object sender, RoutedEventArgs e)
    {
        var x = LabelWidth + (DateTime.Today - _minDate).Days * _dayWidth;
        Scroller.ScrollToHorizontalOffset(Math.Max(0, x - 140 - LabelWidth));
    }

    private void PopOut_Click(object sender, RoutedEventArgs e)
    {
        var owner = Window.GetWindow(this);
        var chart = new GanttChartControl();
        chart.PopOutButton.Visibility = Visibility.Collapsed;
        var w = new Window
        {
            Title = owner?.Title is { Length: > 0 } t ? $"Gantt · {t}" : "Gantt", Width = 1600, Height = 900, MinWidth = 900, MinHeight = 500,
            Content = chart, Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Res("BgBrush"),
        };
        chart.ScaleBox.SelectedIndex = ScaleBox.SelectedIndex;
        chart.PrintScaleBox.SelectedIndex = PrintScaleBox.SelectedIndex;
        chart.RenderRows(_lastRows, _emptyText);
        w.Show();
    }

    /// <summary>Saves the chart as a PDF drawn like the old app's printed Gantt sheet (Services/GanttPdfSheet) and returns its path.</summary>
    /// <summary>Makes the Gantt PDF off the program's thread (a long schedule can take a while), so the
    /// window doesn't freeze. The rows and scale are taken now, on the program's thread.</summary>
    public System.Threading.Tasks.Task<string> ExportPdf(string title, string subtitle)
    {
        var safe = string.Concat(title.Select(c => char.IsLetterOrDigit(c) ? c : '-'));
        var path = System.IO.Path.Combine(AppDbContext.PdfFolder, $"Gantt-{safe}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
        var rows = _lastRows.ToList();
        var scale = PrintScale();
        return MettleShopManager.Services.UiBusy.Run(() => { MettleShopManager.Services.GanttPdfSheet.Generate(path, title, rows, scale); return path; });
    }

    /// <summary>The scale picked under "Print scale" ("Same as chart" follows the chart scale box).</summary>
    public string PrintScale()
    {
        static string Chart(int i) => i switch { 1 => "day", 2 => "week", 3 => "month", 4 => "quarter", 5 => "hour", _ => "fit" };
        return (PrintScaleBox?.SelectedIndex ?? 0) switch
        {
            1 => "fit", 2 => "hour", 3 => "day", 4 => "week", 5 => "month", 6 => "quarter",
            _ => Chart(ScaleBox?.SelectedIndex ?? 0),
        };
    }

    /// <summary>Print: opens the printable Gantt sheet (same layout as the old app's printed Gantt) so it can be printed from the PDF viewer.</summary>
    public async void Print(string title)
    {
        try
        {
            var path = await ExportPdf(title, "");
            MettleShopManager.Services.Shell.Open(path);
        }
        catch (Exception ex) { MessageBox.Show("Couldn't make the printable Gantt: " + ex.Message, "Print Gantt", MessageBoxButton.OK, MessageBoxImage.Warning); }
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
        // Rows keep the order set by dragging (SortOrder); tasks never ordered go by start date.
        static int Key(ProjectTaskViewModel t) => t.SortOrder > 0 ? t.SortOrder : int.MaxValue;
        foreach (var t in tasks.Where(t => !t.IsPhase && !children.Contains(t)).Concat(phases)
                     .OrderBy(Key).ThenBy(t => t.StartMoment).ThenBy(t => t.IsPhase ? 0 : 1))
        {
            rows.Add(Row(t, crit, 0));
            if (t.IsPhase)
                foreach (var c in tasks.Where(c => children.Contains(c) && c.Phase == t).OrderBy(Key).ThenBy(c => c.StartMoment))
                    rows.Add(Row(c, crit, 1));
        }
        var idx = new Dictionary<object, int>();
        for (int i = 0; i < rows.Count; i++) if (rows[i].Source != null) idx[rows[i].Source!] = i;
        foreach (var r in rows)
            if (r.Source is ProjectTaskViewModel tv)
                foreach (var d in tv.Deps)
                    if (idx.TryGetValue(d.Task, out var pi)) r.Preds.Add((pi, d.Type));
        return rows;
    }

    public static GanttRow Row(ProjectTaskViewModel t, HashSet<ProjectTaskViewModel> crit, int indent)
    {
        var row = BaseRow(t, crit, indent);
        // A task split over days: one bar per part.
        foreach (var (s, h) in MettleShopManager.Models.ProjectTask.ParseParts(t.Parts))
        {
            var ps = ShopCalendar.NextWorkMoment(s);
            var pe = ShopCalendar.AddWorkHours(ps, h);
            row.Segments.Add(new GanttSegment(ps, pe, t.Color ?? "", $"{t.Name} - part: {ps:ddd MM/dd h:mm tt} - {pe:h:mm tt} ({h:0.##} h)"));
        }
        return row;
    }

    private static GanttRow BaseRow(ProjectTaskViewModel t, HashSet<ProjectTaskViewModel> crit, int indent) => new()
    {
        Label = t.Name, Start = t.StartDate.Date, End = t.EndDate, Indent = indent,
        StartAt = t.IsHourly ? t.StartMoment : null, EndAt = t.IsHourly ? t.EndMoment : null,
        Kind = t.IsPhase ? "phase" : t.IsMilestone ? "milestone" : "task",
        Percent = t.PercentComplete, Critical = crit.Contains(t), Late = t.IsLate,
        BaselineStart = t.BaselineStart, BaselineEnd = t.BaselineEnd, Status = t.Status, Source = t,
        Color = t.IsPhase && !string.IsNullOrWhiteSpace(t.Color) ? t.Color : null,
        Tip = $"{t.Name}\n{t.StartLabel} - {t.EndLabel} ({t.DurationLabel}) · {t.PercentComplete}% · {t.Status}" +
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
                    cur = c.Deps.OrderByDescending(d => MettleShopManager.Models.ProjectTask.Bound(d.Task.StartMoment, d.Task.EndMoment, d.Type, d.Lag, c.DurationDays, c.DurationHours))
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
