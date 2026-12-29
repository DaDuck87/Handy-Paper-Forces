using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MettleShopManager.Controls;

/// <summary>Simple multi-series line chart (like the old app's "Last 6 months" charts). Set Labels + Series, then call Render().</summary>
public class LineChart : Grid
{
    public static readonly Brush[] Palette =
    {
        Freeze(new SolidColorBrush(Color.FromRgb(0x00, 0x38, 0xA8))),
        Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x59, 0x10))),
        Freeze(new SolidColorBrush(Color.FromRgb(0x1F, 0x9D, 0x6B))),
        Freeze(new SolidColorBrush(Color.FromRgb(0x8E, 0x5C, 0xD9))),
    };
    private static Brush Freeze(SolidColorBrush b) { b.Freeze(); return b; }

    private readonly Canvas _canvas = new() { ClipToBounds = true };
    private readonly WrapPanel _legend = new() { Margin = new Thickness(0, 6, 0, 0) };
    public List<string> Labels { get; set; } = new();
    public List<(string Name, List<decimal> Values)> Series { get; set; } = new();
    public string ValueFormat { get; set; } = "C0";

    public LineChart()
    {
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Children.Add(_canvas);
        SetRow(_legend, 1);
        Children.Add(_legend);
        MinHeight = 220;
        SizeChanged += (_, _) => Render();
    }

    private Brush Res(string key) => TryFindResource(key) as Brush ?? Brushes.Gray;

    public void Render()
    {
        _canvas.Children.Clear();
        _legend.Children.Clear();
        double w = _canvas.ActualWidth, h = _canvas.ActualHeight;
        if (w < 50 || h < 50 || Labels.Count == 0) return;

        const double L = 72, R = 14, T = 10, B = 26;
        double pw = w - L - R, ph = h - T - B;
        var all = Series.SelectMany(s => s.Values).Select(v => (double)v).ToList();
        double max = NiceMax(Math.Max(1, all.DefaultIfEmpty(0).Max()));
        double min = all.DefaultIfEmpty(0).Min() < 0 ? -NiceMax(-all.Min()) : 0;
        double range = max - min;
        double X(int i) => L + (Labels.Count > 1 ? pw * i / (Labels.Count - 1) : pw / 2);
        double Y(double v) => T + ph - (v - min) / range * ph;

        var muted = Res("MutedBrush");
        var line = Res("LineBrush");
        for (int t = 0; t <= 4; t++)
        {
            var v = min + range * t / 4;
            _canvas.Children.Add(new Line { X1 = L, X2 = w - R, Y1 = Y(v), Y2 = Y(v), Stroke = line, StrokeThickness = 1 });
            var txt = new TextBlock { Text = v.ToString(ValueFormat, CultureInfo.CurrentCulture), FontSize = 10, Foreground = muted, Width = L - 8, TextAlignment = TextAlignment.Right };
            Canvas.SetLeft(txt, 0); Canvas.SetTop(txt, Y(v) - 7);
            _canvas.Children.Add(txt);
        }
        for (int i = 0; i < Labels.Count; i++)
        {
            var txt = new TextBlock { Text = Labels[i], FontSize = 10, Foreground = muted, Width = 60, TextAlignment = TextAlignment.Center };
            Canvas.SetLeft(txt, X(i) - 30); Canvas.SetTop(txt, T + ph + 6);
            _canvas.Children.Add(txt);
        }
        for (int s = 0; s < Series.Count; s++)
        {
            var brush = Palette[s % Palette.Length];
            var pl = new Polyline { Stroke = brush, StrokeThickness = 2.5, StrokeLineJoin = PenLineJoin.Round };
            for (int i = 0; i < Series[s].Values.Count && i < Labels.Count; i++)
                pl.Points.Add(new Point(X(i), Y((double)Series[s].Values[i])));
            _canvas.Children.Add(pl);
            for (int i = 0; i < pl.Points.Count; i++)
            {
                var dot = new Ellipse { Width = 8, Height = 8, Fill = Res("SurfaceBrush"), Stroke = brush, StrokeThickness = 2.5,
                    ToolTip = $"{Series[s].Name} {Labels[i]}: {Series[s].Values[i].ToString(ValueFormat == "C0" ? "C" : ValueFormat)}" };
                Canvas.SetLeft(dot, pl.Points[i].X - 4); Canvas.SetTop(dot, pl.Points[i].Y - 4);
                _canvas.Children.Add(dot);
            }
            var key = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 14, 0) };
            key.Children.Add(new Border { Width = 12, Height = 12, Background = brush, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 5, 0) });
            key.Children.Add(new TextBlock { Text = Series[s].Name, FontSize = 11 });
            _legend.Children.Add(key);
        }
    }

    private static double NiceMax(double v)
    {
        var p = Math.Pow(10, Math.Floor(Math.Log10(v)));
        foreach (var m in new[] { 1, 2, 2.5, 5, 10 })
            if (v <= m * p) return m * p;
        return 10 * p;
    }
}

/// <summary>Horizontal bar list (label · bar · amount), like the old app's HBars.</summary>
public class HBarList : StackPanel
{
    public void Render(IEnumerable<(string Label, decimal Value)> rows, Brush? color = null, string format = "C")
    {
        Children.Clear();
        var list = rows.ToList();
        if (list.Count == 0) return;
        var max = Math.Max(1m, list.Max(r => r.Value));
        var bar = color ?? LineChart.Palette[1];
        foreach (var (label, value) in list)
        {
            var g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            g.Children.Add(new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var track = new Grid { Height = 14, VerticalAlignment = VerticalAlignment.Center };
            // A negative amount (e.g. a refund or a negative net) gets an empty bar; GridLength
            // throws on negative sizes.
            var frac = Math.Clamp((double)(value / max), 0, 1);
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(frac, GridUnitType.Star) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1 - frac), GridUnitType.Star) });
            track.Children.Add(new Border { Background = bar, CornerRadius = new CornerRadius(3) });
            SetCol(track, 1, g);
            var amt = new TextBlock { Text = value.ToString(format), FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            SetCol(amt, 2, g);
            Children.Add(g);
        }
    }

    private static void SetCol(UIElement e, int col, Grid g) { Grid.SetColumn(e, col); g.Children.Add(e); }
}
