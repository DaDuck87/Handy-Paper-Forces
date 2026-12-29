using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Services;

namespace MettleShopManager.Views;

public partial class JobProfitView : UserControl
{
    private bool _ready;

    public JobProfitView()
    {
        InitializeComponent();
        YearBox.ItemsSource = Enumerable.Range(DateTime.Today.Year - 8, 10).Reverse().ToList();
        YearBox.SelectedItem = DateTime.Today.Year;
        _ready = true;
        Load();
    }

    private void Year_Changed(object sender, SelectionChangedEventArgs e) { if (_ready) Load(); }

    private void Load()
    {
        var year = YearBox.SelectedItem is int y ? y : DateTime.Today.Year;
        var d = JobCostData.Build(year);
        InvoiceGrid.ItemsSource = d.Invoices;
        ProjectGrid.ItemsSource = d.Projects;
        WoGrid.ItemsSource = d.UnbilledWorkOrders;
        var billed = d.Invoices.Sum(r => r.Billed);
        var profit = d.Invoices.Sum(r => r.Profit);
        InvoiceTotals.Text = $"Total · billed {billed:C} · expenses {d.Invoices.Sum(r => r.Expenses):C} · labor {d.Invoices.Sum(r => r.Labor):C} · profit {profit:C}" +
                             (billed != 0 ? $" · margin {Math.Round(profit / billed * 100)}%" : "");
        OrphanNote.Visibility = d.OrphanEntries > 0 ? Visibility.Visible : Visibility.Collapsed;
        OrphanText.Text = $"{d.OrphanEntries} time entr{(d.OrphanEntries == 1 ? "y" : "ies")} ({d.OrphanHours:0.##} h) aren't tied to any job yet, so that labor isn't counted here. Pick a work order or project for them on the Time Clock.";
    }

    private void Print_Click(object sender, System.Windows.RoutedEventArgs e) =>
        MettleShopManager.Services.GridPdf.Export(System.Windows.Window.GetWindow(this), $"Job Profit · {YearBox.SelectedItem}", InvoiceTotals.Text,
            ("By invoice", InvoiceGrid), ("By project (all invoices, expenses and labor)", ProjectGrid), ("Work orders not billed yet", WoGrid));
}
