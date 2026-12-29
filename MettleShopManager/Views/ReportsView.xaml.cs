using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Data;
using MettleShopManager.Services;
using Microsoft.Win32;

namespace MettleShopManager.Views;

public partial class ReportsView : UserControl
{
    private List<ReportDef> _reports = new();
    private bool _ready;

    public ReportsView()
    {
        InitializeComponent();
        YearBox.ItemsSource = Enumerable.Range(DateTime.Today.Year - 8, 10).Reverse().ToList();
        YearBox.SelectedItem = DateTime.Today.Year;
        _ready = true;
        Load();
    }

    private int Year => YearBox.SelectedItem is int y ? y : DateTime.Today.Year;
    private ReportDef? Current => ReportList.SelectedItem as ReportDef;

    private void Load()
    {
        var keep = Current?.Id ?? "pl";
        try { _reports = ReportService.Build(Year, PageAccess.CanSeePayroll).Where(r => PageAccess.CanSeeReport(r.Id)).ToList(); }
        catch (Exception ex) { MessageBox.Show($"Could not build the reports: {ex.Message}", "Reports"); return; }
        ReportList.ItemsSource = _reports;
        ReportList.SelectedItem = _reports.FirstOrDefault(r => r.Id == keep) ?? _reports.First();
    }

    private void Year_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) Load(); }

    private void Report_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (Current == null) return;
        ReportTitle.Text = $"{Current.Title} · {Year}";
        ReportGrid.ItemsSource = Current.ToTable().DefaultView;
    }

    private void ReportGrid_AutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        var idx = int.TryParse(e.PropertyName.TrimStart('c'), out var i) ? i : -1;
        e.Column.Header = Current != null && idx >= 0 && idx < Current.Head.Length ? Current.Head[idx].ToUpperInvariant() : e.PropertyName;
        e.Column.Width = new DataGridLength(1, DataGridLengthUnitType.Star);
    }

    private void Csv_Click(object sender, RoutedEventArgs e)
    {
        if (Current == null) return;
        var name = new string(Current.Title.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"{name}-{Year}.csv" };
        if (dlg.ShowDialog() != true) return;
        Services.SafeFile.WriteText(dlg.FileName, Current.ToCsv());
        MessageBox.Show("Saved. It opens in Excel.", "Export CSV", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Pdf_Click(object sender, RoutedEventArgs e)
    {
        if (Current == null) return;
        try
        {
            using var db = new AppDbContext();
            var path = ReportService.ExportPdf(Current, Year, db.Companies.Find(1) ?? new Models.Company());
            MettleShopManager.Services.Shell.Open(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not create the PDF: {ex.Message}", "Print / PDF");
        }
    }
}
