using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Views;

/// <summary>The old Documents page's "Recurring invoices" list: every repeating invoice in one place.</summary>
public partial class RecurringInvoicesView : UserControl
{
    public class Row
    {
        public int Id { get; set; }
        public string Customer { get; set; } = "";
        public int Number { get; set; }
        public string NumberText => $"#{Number}";
        public decimal Total { get; set; }
        public string Frequency { get; set; } = "Monthly";
        public DateTime? Next { get; set; }
        public bool Active { get; set; }
        public string ActiveText => Active ? "Yes" : "No (stopped)";
        public int Made { get; set; }
    }

    public RecurringInvoicesView()
    {
        InitializeComponent();
        FreqBox.ItemsSource = DocumentEditViewModel.Frequencies;
        Load();
    }

    private Row? Selected => Grid.SelectedItem as Row;

    private void Load()
    {
        using var db = new AppDbContext();
        var made = db.Documents.Where(d => d.RecurrenceSourceId != null).Select(d => d.RecurrenceSourceId!.Value).ToList()
            .GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        var list = db.Documents.Include(d => d.Items).Include(d => d.Client)
            .Where(d => d.Type == DocType.Invoice && (d.IsRecurring || d.NextRunDate != null)).ToList()
            .Select(d => new Row
            {
                Id = d.Id, Number = d.Number, Total = d.Total, Frequency = d.RecurrenceFrequency, Next = d.NextRunDate, Active = d.IsRecurring,
                Customer = d.Client?.Name is { Length: > 0 } n ? n : d.CustomerName,
                Made = made.TryGetValue(d.Id, out var c) ? c : 0,
            })
            .OrderByDescending(r => r.Active).ThenBy(r => r.Next).ToList();
        Grid.ItemsSource = list;
        EditPanel.IsEnabled = false;
    }

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var r = Selected;
        EditPanel.IsEnabled = r != null;
        if (r == null) return;
        FreqBox.SelectedItem = DocumentEditViewModel.Frequencies.Contains(r.Frequency) ? r.Frequency : "Monthly";
        NextBox.SelectedDate = r.Next;
        ActiveBox.IsChecked = r.Active;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not Row r) return;
        using var db = new AppDbContext();
        var d = db.Documents.Find(r.Id);
        if (d == null) return;
        d.RecurrenceFrequency = FreqBox.SelectedItem as string ?? "Monthly";
        d.NextRunDate = NextBox.SelectedDate ?? d.NextRunDate ?? DateTime.Today;
        d.IsRecurring = ActiveBox.IsChecked == true;
        db.SaveChanges();
        Load();
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not Row r) return;
        if (MessageBox.Show($"Stop repeating invoice {r.Number}? The invoice itself and the drafts already made stay.", "Recurring invoices",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        using var db = new AppDbContext();
        var d = db.Documents.Find(r.Id);
        if (d == null) return;
        d.IsRecurring = false;
        d.NextRunDate = null;
        db.SaveChanges();
        Load();
    }

    private void Generate_Click(object sender, RoutedEventArgs e)
    {
        var n = RecurringInvoiceService.GenerateDueInvoices();
        MessageBox.Show(n == 0 ? "No recurring invoices are due right now." : $"{n} recurring invoice(s) were created as drafts.",
            "Recurring invoices", MessageBoxButton.OK, MessageBoxImage.Information);
        Load();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not Row r) return;
        new DocumentEditWindow(DocType.Invoice, r.Id) { Owner = Window.GetWindow(this) }.ShowRecord();
        Load();
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Open_Click(sender, e);
}
