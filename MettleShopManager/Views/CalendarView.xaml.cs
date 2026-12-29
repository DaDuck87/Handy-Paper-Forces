using System;
using MettleShopManager.Services;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Views;

/// <summary>Month calendar of scheduled work orders and invoice due dates (like the old app's Calendar).</summary>
public partial class CalendarView : UserControl
{
    private DateTime _month = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    public CalendarView()
    {
        InitializeComponent();
        foreach (var d in new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" })
            DayHeaders.Children.Add(new TextBlock { Text = d, FontWeight = FontWeights.Bold, Foreground = Res("MutedBrush"), Margin = new Thickness(6, 0, 0, 0) });
        Render();
    }

    private static Brush Res(string key) => (Brush)Application.Current.FindResource(key);
    private static Brush Hex(string hex) { var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!; b.Freeze(); return b; }

    private void Prev_Click(object sender, RoutedEventArgs e) { _month = _month.AddMonths(-1); Render(); }
    private void Next_Click(object sender, RoutedEventArgs e) { _month = _month.AddMonths(1); Render(); }
    private void Today_Click(object sender, RoutedEventArgs e) { _month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1); Render(); }

    private void Render()
    {
        MonthTitle.Text = _month.ToString("MMMM yyyy");
        DaysGrid.Children.Clear();

        var start = _month.AddDays(-(int)_month.DayOfWeek);
        var end = start.AddDays(42);

        List<WorkOrder> wos;
        List<Document> due;
        List<WorkOrder> unscheduled;
        List<(Project P, DateTime From, DateTime To, List<ProjectTask> Tasks, Dictionary<DateTime, List<ProjectTask>> ByDay)> projects;
        using (var db = new AppDbContext())
        {
            wos = db.WorkOrders.Include(w => w.Client)
                .Where(w => w.ScheduledDate != null && w.ScheduledDate >= start && w.ScheduledDate < end && w.Status != "Cancelled")
                .ToList();
            due = db.Documents.Include(d => d.Items).Include(d => d.Payments)
                .Where(d => d.Type == DocType.Invoice && d.Due != null && d.Due >= start && d.Due < end)
                .AsEnumerable().Where(d => d.Balance > 0).ToList();
            // Current projects: from the first task's start to the last task's finish (or the project's
            // own start and target when it has no tasks yet).
            projects = db.Projects.AsNoTracking().Include(p => p.Tasks).Include(p => p.Client)
                .Where(p => p.Status != "Completed" && p.Status != "Cancelled").ToList()
                .Select(p =>
                {
                    // Days with work are exactly the days the Gantt draws blocks on (the Gantt is the master).
                    var work = p.Tasks.Where(t => !t.IsPhase).ToList();
                    var byDay = new Dictionary<DateTime, List<ProjectTask>>();
                    foreach (var t in work)
                        foreach (var (ps, pe) in GanttRow.TaskPieces(t))
                            for (var d = ps.Date; d <= (pe.TimeOfDay == TimeSpan.Zero && pe > ps ? pe.AddDays(-1) : pe).Date; d = d.AddDays(1))
                            {
                                if (!byDay.TryGetValue(d, out var l)) byDay[d] = l = new List<ProjectTask>();
                                if (!l.Contains(t)) l.Add(t);
                            }
                    var from = byDay.Count > 0 ? byDay.Keys.Min() : p.StartDate.Date;
                    var to = byDay.Count > 0 ? byDay.Keys.Max() : (p.EndDate ?? p.StartDate).Date;
                    return (P: p, From: from, To: to < from ? from : to, Tasks: work, ByDay: byDay);
                })
                .Where(x => x.From < end && x.To >= start)
                .OrderBy(x => x.From).ThenBy(x => x.P.Number).ToList();
            unscheduled = db.WorkOrders.Include(w => w.Client)
                .Where(w => w.ScheduledDate == null && w.Status != "Completed" && w.Status != "Cancelled")
                .OrderBy(w => w.Number).ToList();
        }

        for (int i = 0; i < 42; i++)
        {
            var day = start.AddDays(i).Date;
            var inMonth = day.Month == _month.Month;
            var isToday = day == DateTime.Today;

            var cell = new Border
            {
                BorderBrush = Res("LineBrush"),
                BorderThickness = new Thickness(0, 0, 1, 1),
                Background = isToday ? Res("ChipBrush") : Brushes.Transparent,
                Padding = new Thickness(4),
                MinHeight = 80,
            };
            var stack = new StackPanel();
            var header = new DockPanel();
            var plus = new Button
            {
                Content = "+", Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(0),
                ToolTip = "New work order on this day", Tag = day, FontSize = 11,
            };
            plus.Click += (s, _) => NewWorkOrder((DateTime)((Button)s).Tag);
            DockPanel.SetDock(plus, Dock.Right);
            header.Children.Add(plus);
            header.Children.Add(new TextBlock
            {
                Text = day.Day.ToString(),
                FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                Foreground = inMonth ? Res("DarkBrush") : Res("MutedBrush"),
                Opacity = inMonth ? 1 : 0.6,
                VerticalAlignment = VerticalAlignment.Center,
            });
            stack.Children.Add(header);

            foreach (var w in wos.Where(w => w.ScheduledDate!.Value.Date == day))
            {
                var (bg, fg) = w.Status switch
                {
                    "In Progress" => (Hex("#C2410C"), Brushes.White),
                    "Completed" => (Hex("#5F7485"), Brushes.White),
                    _ => (Hex("#0038A8"), Brushes.White),
                };
                var name = w.Client?.Name;
                if (string.IsNullOrWhiteSpace(name)) name = string.IsNullOrWhiteSpace(w.Job) ? $"WO WO:{w.Number}" : w.Job;
                var chip = Chip(name!, bg, fg, null, $"WO WO:{w.Number} · {w.Job} · {(string.IsNullOrWhiteSpace(w.AssignedTo) ? "Unassigned" : w.AssignedTo)}");
                var id = w.Id;
                chip.Click += (_, _) => OpenWorkOrder(id);
                stack.Children.Add(chip);
            }
            for (int pi = 0; pi < projects.Count; pi++)
            {
                var (p, from, to, tasks, byDay) = projects[pi];
                bool isTarget = p.EndDate?.Date == day;
                bool hasWork = byDay.TryGetValue(day, out var dayTasks) || (byDay.Count == 0 && day >= from && day <= to && ShopCalendar.IsWorkDay(day));
                if (!isTarget && !hasWork) continue;
                var today = (dayTasks ?? new List<ProjectTask>()).OrderBy(t => t.StartMoment).Select(t => t.Name).ToList();
                var tip = $"{p.NumberLabel} {p.Name}" + (p.Client != null ? $" · {p.Client.Name}" : "") + $"\n{from:MM/dd/yyyy} - {to:MM/dd/yyyy} · {p.Status}"
                          + (p.EndDate is DateTime tg ? $"\nTarget {tg:MM/dd/yyyy}" : "")
                          + (today.Count > 0 ? "\nThis day: " + string.Join(", ", today.Take(6)) + (today.Count > 6 ? $" (+{today.Count - 6} more)" : "") : "");
                var label = (isTarget ? "\u2691 Target: " : "") + p.Name;
                var chip = Chip(label, Hex(ProjectColors[pi % ProjectColors.Length]), Brushes.White, null, tip);
                var pid = p.Id;
                chip.Click += (_, _) => OpenProject(pid);
                stack.Children.Add(chip);
            }
            foreach (var d in due.Where(d => MettleShopManager.Services.PageAccess.CanOpenRecord("Invoice") && d.Due!.Value.Date == day))
            {
                var chip = Chip($"Due #{d.Number}", Brushes.Transparent, Res("DarkBrush"), Hex("#FF5910"), $"Balance {d.Balance:C}");
                var id = d.Id;
                chip.Click += (_, _) => OpenInvoice(id);
                stack.Children.Add(chip);
            }

            cell.Child = stack;
            DaysGrid.Children.Add(cell);
        }

        UnscheduledGrid.ItemsSource = unscheduled;
        UnscheduledPanel.Visibility = unscheduled.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static Button Chip(string text, Brush bg, Brush fg, Brush? border, string tip) => new()
    {
        Content = new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis },
        Background = bg,
        Foreground = fg,
        BorderBrush = border ?? bg,
        BorderThickness = new Thickness(border == null ? 0 : 1.5),
        Padding = new Thickness(5, 1, 5, 1),
        Margin = new Thickness(0, 3, 0, 0),
        FontSize = 11,
        HorizontalContentAlignment = HorizontalAlignment.Left,
        ToolTip = tip,
    };

    private void NewWorkOrder(DateTime day)
    {
        var win = new WorkOrderEditWindow(null, null, day) { Owner = Window.GetWindow(this) };
        if (win.ShowRecord() == true) Render();
    }

    // Dark greens and teals so white text stays readable in both themes.
    private static readonly string[] ProjectColors = { "#1E7A4C", "#0F6E6E", "#3F7A1E", "#14634F", "#2E6B3A" };

    private void OpenProject(int id)
    {
        new ProjectEditWindow(id) { Owner = Window.GetWindow(this) }.ShowRecord();
        Render();
    }

    private void OpenWorkOrder(int id)
    {
        var win = new WorkOrderEditWindow(id, null) { Owner = Window.GetWindow(this) };
        if (win.ShowRecord() == true) Render();
    }

    private void OpenInvoice(int id)
    {
        var win = new DocumentEditWindow(DocType.Invoice, id) { Owner = Window.GetWindow(this) };
        win.ShowRecord();
        Render();
    }

    private void Unscheduled_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (UnscheduledGrid.SelectedItem is WorkOrder w) OpenWorkOrder(w.Id);
    }
}
