using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Services;

namespace MettleShopManager.Views;

/// <summary>The old app's Financial Tracking › Overview: month metrics, income &amp; costs, 6-month trends,
/// expenses by category and payments received.</summary>
public partial class FinancialOverviewView : UserControl
{
    private readonly FinanceData _data = FinanceData.Load();
    private readonly bool _showPayroll = PageAccess.CanSeePayroll;
    private bool _ready;

    public FinancialOverviewView()
    {
        InitializeComponent();
        var months = CultureInfo.CurrentCulture.DateTimeFormat.MonthNames.Take(12).ToList();
        MonthBox.ItemsSource = months;
        var years = Enumerable.Range(DateTime.Today.Year - 6, 8).Reverse().ToList();
        YearBox.ItemsSource = years;
        MonthBox.SelectedIndex = DateTime.Today.Month - 1;
        YearBox.SelectedItem = DateTime.Today.Year;
        _ready = true;
        Render();
    }

    private int Y => YearBox.SelectedItem is int y ? y : DateTime.Today.Year;
    private int M => MonthBox.SelectedIndex + 1;

    private void Period_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) Render(); }
    private void Prev_Click(object sender, RoutedEventArgs e) => Shift(-1);
    private void Next_Click(object sender, RoutedEventArgs e) => Shift(1);

    private void Shift(int d)
    {
        var dt = new DateTime(Y, M, 1).AddMonths(d);
        _ready = false;
        if (!((System.Collections.Generic.List<int>)YearBox.ItemsSource).Contains(dt.Year)) { _ready = true; return; }
        YearBox.SelectedItem = dt.Year;
        MonthBox.SelectedIndex = dt.Month - 1;
        _ready = true;
        Render();
    }

    private void Render()
    {
        int y = Y, m = M;
        var issued = _data.Invoiced(y, m);
        var paid = _data.PaymentsReceived(y, m);
        var spent = _data.ExpensesIn(y, m);
        var pay = _showPayroll ? _data.Payroll(y, m) : 0;   // without it, net is labelled "before payroll" so it doesn't give payroll away
        var net = paid - spent - pay;
        var pct = _data.Company.TaxSetAsidePct;

        Metrics.Children.Clear();
        AddMetric(issued.ToString("C"), "Invoices issued");
        AddMetric(paid.ToString("C"), "Payments received");
        AddMetric(_data.OutstandingReceivables.ToString("C"), "Outstanding receivables (all time)");
        AddMetric(spent.ToString("C"), "Expenses");
        if (_showPayroll) AddMetric(pay.ToString("C"), "Payroll (gross pay)");
        AddMetric(net.ToString("C"), _showPayroll ? "Net cash after expenses & payroll" : "Net cash before payroll");
        AddMetric(_data.TaxInvoiced(y, m).ToString("C"), "Sales tax invoiced");

        while (IncomeCosts.Children.Count > 1) IncomeCosts.Children.RemoveAt(1);
        Row("Invoice total", issued);
        Row("Payments received", paid);
        Row("Business expenses", spent);
        if (_showPayroll) Row("Payroll (gross pay)", pay);
        Row(_showPayroll ? "Net cash" : "Net cash before payroll", net, true);
        if (_showPayroll) IncomeCosts.Children.Add(new TextBlock
        {
            Text = $"Suggested tax set-aside ({pct:0.#}% of net): {Math.Max(0, net) * pct / 100m:C}",
            Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0),
        });

        var months = FinanceData.LastMonths(y, m).ToList();
        var labels = months.Select(t => new DateTime(t.Year, t.Month, 1).ToString("MMM")).ToList();
        TrendChart.Labels = labels;
        TrendChart.Series = new()
        {
            ("Invoiced", months.Select(t => _data.Invoiced(t.Year, t.Month)).ToList()),
            ("Payments received", months.Select(t => _data.PaymentsReceived(t.Year, t.Month)).ToList()),
            ("Expenses", months.Select(t => _data.ExpensesIn(t.Year, t.Month)).ToList()),
        };
        if (_showPayroll) TrendChart.Series.Add(("Payroll", months.Select(t => _data.Payroll(t.Year, t.Month)).ToList()));
        TrendChart.Render();
        ExpenseChart.Labels = labels;
        ExpenseChart.Series = new() { ("Expenses", months.Select(t => _data.ExpensesIn(t.Year, t.Month)).ToList()) };
        ExpenseChart.Render();

        var cats = _data.Expenses.Where(e => FinanceData.InMonth(e.Date, y, m))
            .GroupBy(e => string.IsNullOrWhiteSpace(e.Category) ? "Other" : e.Category)
            .Select(g => (g.Key, g.Sum(e => e.Amount))).OrderByDescending(r => r.Item2).ToList();
        CategoryTitle.Text = $"{new DateTime(y, m, 1):MMMM} by category";
        CategoryBars.Render(cats);
        NoExpenses.Visibility = cats.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        PaymentsTitle.Text = $"Payments received · {new DateTime(y, m, 1):MMMM yyyy}";
        PaymentsGrid.ItemsSource = _data.Invoices
            .SelectMany(d => d.Payments.Select(p => new { p.Date, Invoice = "#" + d.Number, Client = d.CustomerName, p.Method, p.Reference, p.Amount }))
            .Where(p => FinanceData.InMonth(p.Date, y, m)).OrderByDescending(p => p.Date).ToList();
    }

    private void AddMetric(string value, string label)
    {
        var b = new Border { Style = (Style)FindResource("Card"), Width = 200 };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = value, Style = (Style)FindResource("Num") });
        sp.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("Lbl") });
        b.Child = sp;
        Metrics.Children.Add(b);
    }

    private void Row(string label, decimal value, bool bold = false)
    {
        var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(new TextBlock { Text = label, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal });
        var v = new TextBlock { Text = value.ToString("C"), FontWeight = FontWeights.Bold };
        Grid.SetColumn(v, 1);
        g.Children.Add(v);
        if (bold) { g.Margin = new Thickness(0, 8, 0, 0); }
        IncomeCosts.Children.Add(g);
    }
}
