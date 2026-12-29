using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using MettleShopManager.Services;
using Microsoft.Win32;

namespace MettleShopManager.Views;

/// <summary>Project financials (old app's FinTab): money in/out, cash-flow chart, ledger, expected cash, vendors.</summary>
public partial class ProjectMoneyView : UserControl
{
    private ProjectFinance? _f;
    private string _projectName = "project";
    private List<CashRow> _visible = new();

    public ProjectMoneyView()
    {
        InitializeComponent();
        // The labor rows name each person and their hours; the labor total stays in the figures above.
        if (!MettleShopManager.Services.PageAccess.CanManageTime) { LaborBox.IsChecked = false; LaborBox.Visibility = Visibility.Collapsed; }
    }

    public void Show(ProjectFinance? f, string projectName)
    {
        _f = f;
        _projectName = projectName;
        Metrics.Children.Clear();
        if (f == null) return;

        AddMetric(f.Received, "Money in (received)");
        AddMetric(f.CashOut, "Cash paid out");
        AddMetric(f.NetCash, "Net cash position");
        AddMetric(f.LaborCost, $"Labor cost ({f.LaborHours:0.#} h) · not cash");
        AddMetric(f.NetCash - f.LaborCost, "Profit after labor");
        AddMetric(f.Billed, "Billed to customer");
        AddMetric(f.Owed, "Still owed by customer");
        AddMetric(f.Committed, "Open vendor commitments");
        AddMetric(f.SalesTaxReceived, "Sales tax inside money received");

        var cashNow = f.Ledger(false).LastOrDefault()?.Balance ?? 0;
        var expected = f.Expected(cashNow);
        ExpectedGrid.ItemsSource = expected;
        ExpectedEmpty.Visibility = expected.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        VendorGrid.ItemsSource = f.Vendors();
        ApplyFilter();
    }

    private void AddMetric(decimal value, string label)
    {
        var b = new Border { Style = (Style)FindResource("MetricCard") };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = value.ToString("C"), Style = (Style)FindResource("MetricNum") });
        sp.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("MetricLbl") });
        b.Child = sp;
        Metrics.Children.Add(b);
    }

    private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();

    private void ApplyFilter()
    {
        if (_f == null || LedgerGrid == null) return;
        var rows = _f.Ledger(LaborBox.IsChecked == true);
        var q = (SearchBox.Text ?? "").Trim().ToLowerInvariant();
        var kind = KindBox.SelectedIndex;
        _visible = rows.Where(r =>
                (kind == 0 || (kind == 1 ? r.Kind == "in" : r.Kind != "in")) &&
                (FromBox.SelectedDate is not DateTime from || (r.Date ?? DateTime.MaxValue) >= from) &&
                (ToBox.SelectedDate is not DateTime to || (r.Date ?? DateTime.MinValue) <= to) &&
                (q.Length == 0 || (r.Type + " " + r.What + " " + r.Party).ToLowerInvariant().Contains(q)))
            .ToList();

        var view = new ListCollectionView(_visible);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(CashRow.MonthLabel)));
        LedgerGrid.ItemsSource = view;
        LedgerTotals.Text = $"{_visible.Count} rows · in {_visible.Sum(r => r.In):C} · out {_visible.Sum(r => r.Out):C} · net {_visible.Sum(r => r.In - r.Out):C}";

        MonthGrid.ItemsSource = _visible.GroupBy(r => r.MonthKey).Select(g => new
        {
            Month = g.First().MonthLabel, In = g.Sum(r => r.In), Out = g.Sum(r => r.Out), Net = g.Sum(r => r.In - r.Out),
        }).ToList();

        // Chart: running totals per month over all rows (not just the filtered ones).
        var months = rows.Where(r => r.Date != null).Select(r => r.Date!.Value).DefaultIfEmpty(DateTime.Today)
            .Select(d => new DateTime(d.Year, d.Month, 1)).Distinct().OrderBy(d => d).ToList();
        if (months.Count == 1) months.Insert(0, months[0].AddMonths(-1));
        decimal cin = 0, cout = 0;
        var ins = new List<decimal>(); var outs = new List<decimal>(); var nets = new List<decimal>();
        foreach (var m in months)
        {
            cin += rows.Where(r => r.Date is DateTime d && d.Year == m.Year && d.Month == m.Month).Sum(r => r.In);
            cout += rows.Where(r => r.Date is DateTime d && d.Year == m.Year && d.Month == m.Month).Sum(r => r.Out);
            ins.Add(cin); outs.Add(cout); nets.Add(cin - cout);
        }
        Chart.Labels = months.Select(m => m.ToString("MMM yy")).ToList();
        Chart.Series = new List<(string, List<decimal>)> { ("Money in", ins), ("Money out", outs), ("Net", nets) };
        Chart.Render();
    }

    private void Csv_Click(object sender, RoutedEventArgs e)
    {
        var safe = new string(_projectName.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"cash-flow-ledger-{safe}.csv" };
        if (dlg.ShowDialog() != true) return;
        var rows = new List<IEnumerable<string>> { new[] { "Date", "Type", "Description", "Party", "Money in", "Money out", "Balance" } };
        rows.AddRange(_visible.Select(r => new[]
        {
            r.Date?.ToString("yyyy-MM-dd") ?? "", r.Type, r.What, r.Party,
            r.In != 0 ? r.In.ToString("0.00") : "", r.Out != 0 ? r.Out.ToString("0.00") : "", r.Balance.ToString("0.00"),
        }));
        Services.SafeFile.WriteText(dlg.FileName, CsvWriter.Build(rows));
        MessageBox.Show("Saved. It opens in Excel.", "Export CSV", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void LedgerPdf_Click(object sender, RoutedEventArgs e) =>
        MettleShopManager.Services.GridPdf.Export(Window.GetWindow(this), $"Cash flow ledger · {_projectName}",
            "Actual money received and paid, oldest first. The balance runs across every entry.", (null, LedgerGrid));
}
