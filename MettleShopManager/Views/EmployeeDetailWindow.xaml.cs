using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Views;

/// <summary>The old app's employee page: rate, hours and gross pay this year, contact &amp; employment
/// info, pay records and hours by job.</summary>
public partial class EmployeeDetailWindow : Window
{
    private readonly int _id;
    public bool Changed { get; private set; }

    public EmployeeDetailWindow(int employeeId)
    {
        InitializeComponent();
        _id = employeeId;
        Load();
    }

    private void Load()
    {
        using var db = new AppDbContext();
        var e = db.Employees.Find(_id);
        if (e == null) { Close(); return; }
        var year = DateTime.Today.Year;
        Title = e.Name;
        NameText.Text = e.Name;

        var all = db.TimeClockEntries.Include(t => t.Project).Include(t => t.WorkOrder).ThenInclude(w => w!.Client)
            .Include(t => t.WorkOrder).ThenInclude(w => w!.Project).ToList();
        var rates = LaborCostService.BuildRates(all, db.WorkOrders.ToList(), db.Companies.Find(1) ?? new Company());
        var mine = all.Where(t => t.EmployeeId == _id && t.Hours > 0 && t.ClockIn.Year == year).ToList();
        var pay = db.PayrollRunItems.Include(i => i.PayrollRun).Where(i => i.EmployeeId == _id).ToList()
            .OrderByDescending(i => i.PayrollRun!.RunDate).ToList();

        Metrics.Children.Clear();
        var rate = e.PayType == "Salary" ? $"{e.SalaryPerPeriod:C} / pay period" : $"{e.HourlyRate:C} / hr";
        Metric(rate, $"{(string.IsNullOrWhiteSpace(e.Position) ? "Employee" : e.Position)} · {e.PayType}");
        bool showTime = PageAccess.CanManageTime || CurrentSession.CurrentUser?.EmployeeId == _id;
        JobsCard.Visibility = showTime ? Visibility.Visible : Visibility.Collapsed;
        if (showTime) Metric($"{mine.Sum(t => t.Hours):0.00} h", $"Hours clocked in {year}");
        Metric(pay.Where(i => i.PayrollRun!.RunDate.Year == year).Sum(i => i.GrossPay).ToString("C"), $"Gross pay in {year}");

        while (ContactPanel.Children.Count > 1) ContactPanel.Children.RemoveAt(1);
        Kv(ContactPanel, "Contact phone", e.Phone);
        Kv(ContactPanel, "Contact email", e.Email);
        Kv(ContactPanel, "Home address", e.Address);
        while (EmploymentPanel.Children.Count > 1) EmploymentPanel.Children.RemoveAt(1);
        Kv(EmploymentPanel, "Position", e.Position);
        Kv(EmploymentPanel, "Hire date", e.HireDate?.ToString("MM/dd/yyyy") ?? "");
        Kv(EmploymentPanel, "Emergency contact name", e.EmergencyContactName);
        Kv(EmploymentPanel, "Emergency contact phone", e.EmergencyContactPhone);
        Kv(EmploymentPanel, "Notes", e.Notes);

        PayGrid.ItemsSource = pay.Take(24).Select(i => new
        {
            Date = i.PayrollRun!.RunDate, Hours = i.RegularHours + i.OvertimeHours, Gross = i.GrossPay, i.Withheld, Net = i.NetPay,
        }).ToList();
        JobsTitle.Text = $"Hours by work order / project · {year}";
        JobsGrid.ItemsSource = mine.GroupBy(t => LaborCostService.JobLabel(t)).Select(g => new
        {
            Job = g.Key,
            Project = g.Select(t => t.Project?.Name ?? t.WorkOrder?.Project?.Name).FirstOrDefault(n => n != null) ?? "—",
            Hours = g.Sum(t => t.Hours),
            Cost = g.Sum(t => t.Hours * (rates.TryGetValue(t.Id, out var r) ? r : 0)),
        }).OrderByDescending(x => x.Hours).ToList();
    }

    private void Metric(string value, string label)
    {
        var b = new Border { Style = (Style)FindResource("Card"), Width = 230 };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = value, FontSize = 20, FontWeight = FontWeights.Bold });
        sp.Children.Add(new TextBlock { Text = label, Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap });
        b.Child = sp;
        Metrics.Children.Add(b);
    }

    private void Kv(Panel p, string k, string v)
    {
        if (string.IsNullOrWhiteSpace(v)) return;
        p.Children.Add(new TextBlock { Text = k, Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"), FontSize = 11, Margin = new Thickness(0, 4, 0, 0) });
        p.Children.Add(new TextBlock { Text = v, TextWrapping = TextWrapping.Wrap });
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        using var db = new AppDbContext();
        var emp = db.Employees.Find(_id);
        if (emp == null) return;
        if (new EmployeeEditWindow(emp) { Owner = this }.ShowRecord() == true) { Changed = true; Load(); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
