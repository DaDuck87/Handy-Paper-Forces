using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class PayrollRunsView : UserControl
{
    private readonly PayrollRunsViewModel _vm = new();

    public PayrollRunsView()
    {
        InitializeComponent();
        DataContext = _vm;
        _vm.Runs.CollectionChanged += (_, _) => Dispatcher.BeginInvoke(new Action(Summarize));
        Loaded += (_, _) => Summarize();
    }

    /// <summary>Old Payroll tab: gross / withheld / net this month, 6-month trend and gross by employee (pay date = run date).</summary>
    private void Summarize()
    {
        var today = DateTime.Today;
        var month = _vm.Runs.Where(r => r.RunDate.Year == today.Year && r.RunDate.Month == today.Month).ToList();
        Metrics.Children.Clear();
        AddMetric(month.Sum(r => r.TotalGrossPay).ToString("C"), "Gross pay this month");
        AddMetric(month.Sum(r => r.TotalWithheld).ToString("C"), "Withheld this month");
        AddMetric(month.Sum(r => r.TotalNetPay).ToString("C"), "Net pay this month");

        var months = Enumerable.Range(0, 6).Select(i => new DateTime(today.Year, today.Month, 1).AddMonths(i - 5)).ToList();
        PayChart.Labels = months.Select(m => m.ToString("MMM")).ToList();
        PayChart.Series = new()
        {
            ("Gross pay", months.Select(m => _vm.Runs.Where(r => r.RunDate.Year == m.Year && r.RunDate.Month == m.Month).Sum(r => r.TotalGrossPay)).ToList()),
            ("Net pay", months.Select(m => _vm.Runs.Where(r => r.RunDate.Year == m.Year && r.RunDate.Month == m.Month).Sum(r => r.TotalNetPay)).ToList()),
        };
        PayChart.Render();
        var byEmp = month.SelectMany(r => r.Items).GroupBy(i => string.IsNullOrWhiteSpace(i.EmployeeName) ? "Removed employee" : i.EmployeeName)
            .Select(g => (g.Key, g.Sum(i => i.GrossPay))).OrderByDescending(x => x.Item2).ToList();
        EmpBars.Render(byEmp);
        NoPayText.Visibility = byEmp.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AddMetric(string value, string label)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = value, Style = (Style)FindResource("MetricNum") });
        sp.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("MetricLbl") });
        Metrics.Children.Add(new Border { Style = (Style)FindResource("MetricCard"), Child = sp });
    }
}
