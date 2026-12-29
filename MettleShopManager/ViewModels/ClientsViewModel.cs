using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace MettleShopManager.ViewModels;

public class ClientRow
{
    public Client Client { get; init; } = null!;
    public string Name => Client.Name;
    public string Company => Client.Company;
    public string ContactLine => string.Join(" · ", new[] { Client.Contact, Client.Phone, Client.Email }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public string Address => Client.Address;
    public int Documents { get; init; }
    public decimal Balance { get; init; }
    public string BalanceText => Balance > 0 ? Balance.ToString("C") : "—";
}

public class ClientReceivableRow
{
    public string Client { get; init; } = "";
    public int OpenInvoices { get; init; }
    public decimal Balance { get; init; }
    public int WorstDays { get; init; }
    public string Oldest => WorstDays > 0 ? $"{WorstDays} days" : "Not overdue";
}

/// <summary>Clients list (search, documents, balance due), receivables by client, and CSV import.</summary>
public class ClientsViewModel : ViewModelBase
{
    public ObservableCollection<ClientRow> Clients { get; } = new();
    public ObservableCollection<ClientReceivableRow> Receivables { get; } = new();
    public string ReceivablesTotal { get; private set; } = "";

    private ClientRow? _selected;
    public ClientRow? Selected { get => _selected; set => Set(ref _selected, value); }

    private string _search = "";
    public string Search { get => _search; set { if (Set(ref _search, value)) Reload(); } }

    public RelayCommand NewCommand { get; }
    public RelayCommand ViewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand ImportCommand { get; }
    public RelayCommand TemplateCommand { get; }

    public static readonly Dictionary<string, string[]> CsvFields = new()
    {
        ["company"] = new[] { "Company", "Company name", "Business" },
        ["contact"] = new[] { "Contact name", "Contact", "Name" },
        ["display"] = new[] { "Name shown on documents", "Display name", "Billed as" },
        ["phone"] = new[] { "Contact phone", "Phone", "Telephone" },
        ["email"] = new[] { "Contact email", "Email", "E-mail" },
        ["address"] = new[] { "Address", "Billing address", "Mailing address" },
        ["notes"] = new[] { "Notes" },
    };

    public ClientsViewModel()
    {
        NewCommand = new RelayCommand(() => { if (new ClientEditWindow(new Client()) { Owner = Application.Current.MainWindow }.ShowRecord() == true) Reload(); });
        ViewCommand = new RelayCommand(View, () => Selected != null);
        EditCommand = new RelayCommand(() =>
        {
            if (Selected == null) return;
            if (new ClientEditWindow(Selected.Client) { Owner = Application.Current.MainWindow }.ShowRecord() == true) Reload();
        }, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        ImportCommand = new RelayCommand(Import);
        TemplateCommand = new RelayCommand(() => SaveTemplate("clients-template.csv",
            "Company,Contact name,Name shown on documents,Contact phone,Contact email,Address,Notes\n\"Acme Co\",\"Jane Smith\",,\"631-555-0100\",\"jane@acme.com\",\"1 Main St, Holbrook, NY\",\n"));
        Reload();
    }

    public void Reload()
    {
        Clients.Clear(); Receivables.Clear();
        using var db = new AppDbContext();
        var docs = db.Documents.Include(d => d.Items).Include(d => d.Payments).ToList();
        var q = (Search ?? "").Trim().ToLowerInvariant();
        foreach (var c in db.Clients.ToList().OrderBy(c => c.Name))
        {
            var name = c.Name.Trim().ToLowerInvariant();
            var mine = docs.Where(d => d.ClientId == c.Id || (d.ClientId == null && d.CustomerName.Trim().ToLowerInvariant() == name)).ToList();
            if (q.Length > 0 && !$"{c.Name} {c.Company} {c.Contact} {c.Phone} {c.Email} {c.Address}".ToLowerInvariant().Contains(q)) continue;
            Clients.Add(new ClientRow
            {
                Client = c, Documents = mine.Count,
                Balance = mine.Where(d => d.Type == DocType.Invoice).Sum(d => Math.Max(0, d.Balance)),
            });
        }
        foreach (var g in docs.Where(d => d.Type == DocType.Invoice && d.Balance > 0)
                     .GroupBy(d => string.IsNullOrWhiteSpace(d.CustomerName) ? "(No client)" : d.CustomerName.Trim())
                     .OrderByDescending(g => g.Sum(d => d.Balance)))
            Receivables.Add(new ClientReceivableRow
            {
                Client = g.Key, OpenInvoices = g.Count(), Balance = g.Sum(d => d.Balance),
                WorstDays = g.Max(d => Math.Max(0, (DateTime.Today - d.EffectiveDue).Days)),
            });
        ReceivablesTotal = Receivables.Count == 0 ? "Nobody owes you anything right now." :
            $"Total: {Receivables.Sum(r => r.OpenInvoices)} open invoices · {Receivables.Sum(r => r.Balance):C} due";
        OnPropertyChanged(nameof(ReceivablesTotal));
    }

    public void View()
    {
        if (Selected == null) return;
        var w = new ClientDetailWindow(Selected.Client.Id) { Owner = Application.Current.MainWindow };
        w.ShowRecord();
        Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        if (MessageBox.Show($"Delete client \"{Selected.Name}\"? Their invoices, estimates and work orders stay. It goes to the trash for 30 days.",
                "Delete client", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        using var db = new AppDbContext();
        var entity = db.Clients.Find(Selected.Client.Id);
        if (entity != null) { db.Clients.Remove(entity); db.SaveChanges(); }
        Reload();
    }

    private void Import()
    {
        var dlg = new OpenFileDialog { Filter = "CSV files (*.csv)|*.csv", Title = "Import clients from CSV" };
        if (dlg.ShowDialog() != true) return;
        List<Dictionary<string, string>> recs;
        try { recs = CsvService.Records(dlg.FileName, CsvFields); }
        catch (Exception ex) { MessageBox.Show($"Could not read that file: {ex.Message}", "Import"); return; }

        using var db = new AppDbContext();
        var seen = db.Clients.ToList().Select(c => c.Name.Trim().ToLowerInvariant()).ToHashSet();
        var add = new List<Client>();
        int skip = 0;
        foreach (var r in recs)
        {
            var c = new Client
            {
                Company = r.Get("company"), Contact = r.Get("contact"), DisplayName = r.Get("display"),
                Phone = r.Get("phone"), Email = r.Get("email"), Address = r.Get("address"), Notes = r.Get("notes"),
            };
            var nm = c.Name.Trim().ToLowerInvariant();
            if (nm == "" || seen.Contains(nm)) { skip++; continue; }
            seen.Add(nm);
            add.Add(c);
        }
        if (add.Count == 0) { MessageBox.Show($"Nothing to import. {skip} row(s) had no name or already exist.", "Import"); return; }
        if (MessageBox.Show($"Import {add.Count} new client(s)?" + (skip > 0 ? $" {skip} row(s) skipped (no name, or already in your list)." : ""),
                "Import clients", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        db.Clients.AddRange(add);
        db.SaveChanges();
        Reload();
    }

    public static void SaveTemplate(string fileName, string content)
    {
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = fileName };
        if (dlg.ShowDialog() == true) Services.SafeFile.WriteText(dlg.FileName, content);
    }
}
