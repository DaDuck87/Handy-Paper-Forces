using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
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

public class PartsViewModel : ViewModelBase
{
    private List<Part> _all = new();
    public ObservableCollection<Part> Parts { get; } = new();

    private Part? _selected;
    public Part? Selected { get => _selected; set => Set(ref _selected, value); }

    private string _search = "";
    public string Search { get => _search; set { Set(ref _search, value); Filter(); } }
    private bool _showInactive;
    public bool ShowInactive { get => _showInactive; set { Set(ref _showInactive, value); Filter(); } }
    private string _message = "";
    public string Message { get => _message; set => Set(ref _message, value); }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand WhereUsedCommand { get; }
    public RelayCommand ImportCommand { get; }
    public RelayCommand ExportCommand { get; }
    public RelayCommand TemplateCommand { get; }

    public static readonly Dictionary<string, string[]> CsvFields = new()
    {
        ["number"] = new[] { "part number", "partnumber", "number", "part", "part #" },
        ["name"] = new[] { "name", "part name" },
        ["desc"] = new[] { "description", "desc" },
        ["category"] = new[] { "category" },
        ["rev"] = new[] { "revision", "rev" },
        ["uom"] = new[] { "uom", "unit", "unit of measure" },
        ["type"] = new[] { "type", "make/buy", "makebuy", "part type" },
        ["cost"] = new[] { "standard cost", "stdcost", "std cost", "cost", "unit cost" },
        ["lead"] = new[] { "lead time", "leadtime", "lead days", "leaddays" },
        ["reorder"] = new[] { "reorder point", "reorderpoint", "min" },
        ["reorderqty"] = new[] { "reorder quantity", "reorder qty", "reorderqty" },
        ["safety"] = new[] { "safety stock", "safetystock" },
        ["vendor"] = new[] { "vendor", "supplier" },
        ["onhand"] = new[] { "on hand", "onhand", "quantity on hand", "qty" },
    };

    public PartsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        WhereUsedCommand = new RelayCommand(WhereUsed, () => Selected != null);
        ImportCommand = new RelayCommand(Import);
        ExportCommand = new RelayCommand(Export);
        TemplateCommand = new RelayCommand(() => ClientsViewModel.SaveTemplate("parts-template.csv",
            "Part number,Name,Description,Category,Revision,UOM,Type,Standard cost,Lead time,Reorder point,Reorder quantity,Safety stock,Vendor,On hand\r\nBR-100,Steel bracket,3x3 angle bracket,Hardware,A,ea,Buy,4.25,7,50,100,10,Acme Steel,0\r\n"));
        Reload();
    }

    public void Reload()
    {
        using var db = new AppDbContext();
        _all = db.Parts.Include(p => p.Vendor).OrderBy(p => p.PartNumber).ToList();
        Filter();
    }

    private void Filter()
    {
        Parts.Clear();
        var q = (Search ?? "").Trim().ToLowerInvariant();
        foreach (var p in _all.Where(p => (ShowInactive || p.Active) &&
                     (q.Length == 0 || $"{p.PartNumber} {p.Name} {p.Description} {p.Category} {p.Vendor?.Name}".ToLowerInvariant().Contains(q))))
            Parts.Add(p);
    }

    private void New()
    {
        new PartEditWindow(null) { Owner = Application.Current.MainWindow }.ShowRecord();
        Reload();
    }

    public void Edit()
    {
        if (Selected == null) return;
        new PartEditWindow(Selected.Id) { Owner = Application.Current.MainWindow }.ShowRecord();
        Reload();
    }

    private void WhereUsed()
    {
        if (Selected == null) return;
        using var db = new AppDbContext();
        var used = new StockCalculator(db).WhereUsed(Selected.Id, null);
        Message = used.Count == 0 ? $"Where used: {Selected.PartNumber} is in no bills of materials." : $"Where used: {Selected.PartNumber} is in {string.Join(", ", used)}.";
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete part \"{Selected.PartNumber} - {Selected.Name}\"? It goes to the trash for 30 days (Settings > Data & backups). To keep its history, untick Active instead.",
            "Delete part", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Parts.Find(Selected.Id);
        if (entity != null)
        {
            db.Parts.Remove(entity);
            try { db.SaveChanges(); }
            catch (DbUpdateException)
            {
                MessageBox.Show("This part is used in a bill of materials or a purchase order. Remove it from there first, or untick Active.",
                    "Can't delete", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        Reload();
    }

    private static decimal Num(string s) =>
        decimal.TryParse(s.Replace("$", ""), NumberStyles.Number, CultureInfo.CurrentCulture, out var d) ? d :
        decimal.TryParse(s.Replace("$", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out d) ? d : 0;

    private void Import()
    {
        var dlg = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv" };
        if (dlg.ShowDialog() != true) return;
        List<Dictionary<string, string>> recs;
        try { recs = CsvService.Records(dlg.FileName, CsvFields); }
        catch (Exception ex) { MessageBox.Show("Could not read that file: " + ex.Message, "Import parts"); return; }
        using var db = new AppDbContext();
        var vendors = db.Vendors.ToList();
        var existing = db.Parts.Select(p => p.PartNumber.ToLower()).ToHashSet();
        int added = 0, skipped = 0;
        foreach (var r in recs)
        {
            var num = r.Get("number").Trim();
            if (num.Length == 0 || !existing.Add(num.ToLower())) { skipped++; continue; }
            var vn = r.Get("vendor").Trim().ToLower();
            var v = vn.Length == 0 ? null : vendors.FirstOrDefault(x => x.Name.ToLower() == vn || (x.Code.Length > 0 && x.Code.ToLower() == vn));
            var type = r.Get("type").Trim().ToLower().StartsWith("out") ? "Outsource" : "Buy";
            var p = new Part
            {
                PartNumber = num, Name = r.Get("name").Length > 0 ? r.Get("name") : r.Get("desc"), Description = r.Get("desc"),
                Category = r.Get("category"), Revision = r.Get("rev").Length > 0 ? r.Get("rev") : "A",
                Unit = r.Get("uom").Length > 0 ? r.Get("uom") : "ea", PartType = type, UnitCost = Num(r.Get("cost")),
                LeadDays = (int)Num(r.Get("lead")), ReorderPoint = Num(r.Get("reorder")), ReorderQuantity = Num(r.Get("reorderqty")),
                SafetyStock = Num(r.Get("safety")), VendorId = v?.Id,
            };
            db.Parts.Add(p);
            db.SaveChanges();
            var onHand = Num(r.Get("onhand"));
            if (onHand != 0) InventoryTransactionService.Post(p.Id, null, "Adjustment", onHand, "CSV import", "Starting quantity");
            added++;
        }
        Message = $"Imported {added} part{(added == 1 ? "" : "s")}" + (skipped > 0 ? $", skipped {skipped} (duplicate or missing part number)." : ".");
        Reload();
    }

    private void Export()
    {
        var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "parts.csv" };
        if (dlg.ShowDialog() != true) return;
        var rows = new List<IEnumerable<string>> { new[] { "Part number", "Name", "Description", "Category", "Revision", "UOM", "Type", "Standard cost", "Lead time", "Reorder point", "Reorder quantity", "Safety stock", "Vendor", "On hand", "Active" } };
        rows.AddRange(_all.Select(p => new[]
        {
            p.PartNumber, p.Name, p.Description, p.Category, p.Revision, p.Unit, p.PartType, p.UnitCost.ToString("0.00"), p.LeadDays.ToString(),
            p.ReorderPoint.ToString("0.###"), p.ReorderQuantity.ToString("0.###"), p.SafetyStock.ToString("0.###"), p.Vendor?.Name ?? "",
            p.QuantityOnHand.ToString("0.###"), p.Active ? "Yes" : "No",
        }));
        Services.SafeFile.WriteText(dlg.FileName, CsvWriter.Build(rows));
        MessageBox.Show("Saved. It opens in Excel.", "Export parts", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
