using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Views;

/// <summary>The old app's client page: totals, contact info, documents, work orders, projects, statements.</summary>
public partial class ClientDetailWindow : Window
{
    private readonly int _id;
    private Client _client = new();
    private List<Document> _docs = new();
    public bool Changed { get; private set; }

    public ClientDetailWindow(int clientId)
    {
        InitializeComponent();
        _id = clientId;
        if (!PageAccess.CanOpenDocumentFolders) FolderButton.Visibility = Visibility.Collapsed;
        if (!PageAccess.CanCreateEstimates) NewEstimateButton.Visibility = Visibility.Collapsed;
        if (!PageAccess.CanCreateInvoices) NewInvoiceButton.Visibility = Visibility.Collapsed;
        Load();
    }

    public static List<Document> DocumentsFor(AppDbContext db, Client c)
    {
        var name = c.Name.Trim().ToLowerInvariant();
        return db.Documents.Include(d => d.Items).Include(d => d.Payments).ToList()
            .Where(d => d.ClientId == c.Id || (d.ClientId == null && d.CustomerName.Trim().ToLowerInvariant() == name))
            .OrderByDescending(d => d.Date).ToList();
    }

    private void Load()
    {
        using var db = new AppDbContext();
        var c = db.Clients.Find(_id);
        if (c == null) { Close(); return; }
        _client = c;
        Title = c.Name;
        NameText.Text = string.IsNullOrWhiteSpace(c.Company) ? c.Name : c.Company;
        // Only the kinds of document the person's role may open.
        _docs = DocumentsFor(db, c).Where(d => PageAccess.CanOpenRecord(d.Type == DocType.Invoice ? "Invoice" : "Estimate")).ToList();
        bool money = PageAccess.CanOpenRecord("Invoice");
        Metrics.Visibility = PrintStatementButton.Visibility = EmailStatementButton.Visibility = money ? Visibility.Visible : Visibility.Collapsed;
        var inv = _docs.Where(d => d.Type == DocType.Invoice).ToList();

        Metrics.Children.Clear();
        Metric(inv.Sum(d => d.Total).ToString("C"), "Total invoiced");
        Metric(inv.Sum(d => d.AmountPaid).ToString("C"), "Total paid");
        Metric(inv.Sum(d => Math.Max(0, d.Balance)).ToString("C"), "Balance due");

        while (ContactPanel.Children.Count > 1) ContactPanel.Children.RemoveAt(1);
        Kv("Company", c.Company);
        Kv("Billed as", !string.IsNullOrWhiteSpace(c.DisplayName) && c.DisplayName != c.Company ? c.DisplayName : "");
        Kv("Contact name", c.Contact);
        Kv("Contact phone", c.Phone);
        Kv("Contact email", c.Email);
        Kv("Billing / mailing address", c.Address);
        Kv("Notes", c.Notes);

        DocsGrid.ItemsSource = _docs.Select(d => new
        {
            d.Id, d.Type, d.Number, d.NumberLabel, d.Date, d.Status, d.Total,
            BalanceText = d.Type == DocType.Invoice && d.Balance > 0 ? d.Balance.ToString("C") : "—",
        }).ToList();
        NoDocs.Visibility = _docs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        WoGrid.ItemsSource = !PageAccess.CanOpenRecord("Work Order") ? null : db.WorkOrders.Where(w => w.ClientId == _id).OrderByDescending(w => w.Number).ToList();
        ProjGrid.ItemsSource = !PageAccess.CanOpenRecord("Project") ? null : db.Projects.Where(p => p.ClientId == _id).OrderBy(p => p.Name).ToList();
    }

    private void Metric(string value, string label)
    {
        var b = new Border { Style = (Style)FindResource("Card"), Width = 230 };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = value, FontSize = 20, FontWeight = FontWeights.Bold });
        sp.Children.Add(new TextBlock { Text = label, Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush") });
        b.Child = sp;
        Metrics.Children.Add(b);
    }

    private void Kv(string k, string v)
    {
        if (string.IsNullOrWhiteSpace(v)) return;
        ContactPanel.Children.Add(new TextBlock { Text = k, Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"), FontSize = 11, Margin = new Thickness(0, 4, 0, 0) });
        ContactPanel.Children.Add(new TextBlock { Text = v, TextWrapping = TextWrapping.Wrap });
    }

    private List<Document> OpenInvoices() => _docs.Where(d => d.Type == DocType.Invoice && d.Balance > 0).OrderBy(d => d.Date).ToList();

    private void PrintStatement_Click(object sender, RoutedEventArgs e)
    {
        using var db = new AppDbContext();
        try
        {
            var path = StatementPdfBuilder.Generate(_client, OpenInvoices(), db.Companies.Find(1) ?? new Company());
            MettleShopManager.Services.Shell.Open(path);
        }
        catch (Exception ex) { MessageBox.Show($"Could not create the statement: {ex.Message}", "Statement"); }
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        try { MettleShopManager.Services.Shell.Open(AppDbContext.JobFolder(_client.Name, null)); }
        catch (Exception ex) { MessageBox.Show("Could not open the folder: " + ex.Message, "Documents folder"); }
    }

    private void EmailStatement_Click(object sender, RoutedEventArgs e)
    {
        using var db = new AppDbContext();
        var co = db.Companies.Find(1) ?? new Company();
        var body = StatementPdfBuilder.Text(_client, OpenInvoices(), co);
        var url = $"mailto:{Uri.EscapeDataString(_client.Email)}?subject={Uri.EscapeDataString($"Statement from {co.Name}")}&body={Uri.EscapeDataString(body)}";
        try { MettleShopManager.Services.Shell.Open(url); }
        catch (Exception ex) { MessageBox.Show($"Could not open your email program: {ex.Message}", "Email statement"); }
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (new ClientEditWindow(_client) { Owner = this }.ShowRecord() == true) { Changed = true; Load(); }
    }

    private void NewEstimate_Click(object sender, RoutedEventArgs e) { new DocumentEditWindow(DocType.Estimate, null, _id) { Owner = this }.ShowRecord(); Load(); }
    private void NewInvoice_Click(object sender, RoutedEventArgs e) { new DocumentEditWindow(DocType.Invoice, null, _id) { Owner = this }.ShowRecord(); Load(); }

    private void DocsGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DocsGrid.SelectedItem == null) return;
        dynamic row = DocsGrid.SelectedItem;
        int id = row.Id; DocType type = row.Type;
        new DocumentEditWindow(type, id) { Owner = this }.ShowRecord();
        Load();
    }

    private void WoGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (WoGrid.SelectedItem is WorkOrder w) { new WorkOrderEditWindow(w.Id, null) { Owner = this }.ShowRecord(); Load(); }
    }

    private void ProjGrid_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (ProjGrid.SelectedItem is Project p) { new ProjectEditWindow(p.Id) { Owner = this }.ShowRecord(); Load(); }
    }
}
