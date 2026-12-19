using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class GanttChartControl : UserControl
{
    private const double DayWidth = 22;
    private const double RowHeight = 28;
    private const double LabelWidth = 160;
    private const double HeaderHeight = 24;

    public GanttChartControl()
    {
        InitializeComponent();
    }

    public void Render(IEnumerable<ProjectTaskViewModel> tasks)
    {
        RootCanvas.Children.Clear();

        var list = tasks.OrderBy(t => t.StartDate).ToList();
        if (list.Count == 0)
        {
            RootCanvas.Width = 300;
            RootCanvas.Height = 40;
            var empty = new TextBlock { Text = "No tasks yet. Add one below.", Foreground = (Brush)FindResource("MutedBrush"), FontStyle = FontStyles.Italic };
            Canvas.SetLeft(empty, 8);
            Canvas.SetTop(empty, 8);
            RootCanvas.Children.Add(empty);
            return;
        }

        var minDate = list.Min(t => t.StartDate).Date;
        var maxDate = list.Max(t => t.EndDate).Date;
        var totalDays = Math.Max(1, (maxDate - minDate).Days + 1);

        RootCanvas.Width = LabelWidth + totalDays * DayWidth + 20;
        RootCanvas.Height = HeaderHeight + list.Count * RowHeight + 10;

        // Date axis header (one tick per week to keep it readable).
        for (int d = 0; d <= totalDays; d += 7)
        {
            var x = LabelWidth + d * DayWidth;
            var date = minDate.AddDays(d);
            var tick = new TextBlock { Text = date.ToString("MM/dd"), FontSize = 10, Foreground = (Brush)FindResource("MutedBrush") };
            Canvas.SetLeft(tick, x);
            Canvas.SetTop(tick, 2);
            RootCanvas.Children.Add(tick);

            var line = new System.Windows.Shapes.Line
            {
                X1 = x, Y1 = HeaderHeight, X2 = x, Y2 = HeaderHeight + list.Count * RowHeight,
                Stroke = (Brush)FindResource("LineBrush"), StrokeThickness = 1
            };
            RootCanvas.Children.Add(line);
        }

        var accent = (Brush)Application_FindAccentBrush();

        for (int i = 0; i < list.Count; i++)
        {
            var t = list[i];
            var y = HeaderHeight + i * RowHeight;

            var label = new TextBlock
            {
                Text = t.Name,
                Width = LabelWidth - 8,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = System.Windows.VerticalAlignment.Center,
                FontSize = 12
            };
            Canvas.SetLeft(label, 0);
            Canvas.SetTop(label, y + (RowHeight - 16) / 2);
            RootCanvas.Children.Add(label);

            var startOffset = (t.StartDate.Date - minDate).Days;
            var barX = LabelWidth + startOffset * DayWidth;
            var barWidth = Math.Max(DayWidth * 0.6, t.DurationDays * DayWidth - 2);

            var bar = new System.Windows.Shapes.Rectangle
            {
                Width = barWidth,
                Height = RowHeight - 8,
                Fill = accent,
                RadiusX = 3,
                RadiusY = 3,
                ToolTip = $"{t.Name}\n{t.StartDate:MM/dd/yyyy} - {t.EndDate:MM/dd/yyyy} ({t.DurationDays}d)"
            };
            Canvas.SetLeft(bar, barX);
            Canvas.SetTop(bar, y + 4);
            RootCanvas.Children.Add(bar);
        }
    }

    private static Brush Application_FindAccentBrush()
    {
        if (System.Windows.Application.Current?.Resources["AccentBrush"] is Brush b) return b;
        return Brushes.SteelBlue;
    }
}
