using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class PartEditViewModel : ViewModelBase
{
    private int? _id;
    public bool IsSaved => _id != null;

    private string _partNumber = "";
    public string PartNumber { get => _partNumber; set => Set(ref _partNumber, value); }

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }

    private string _unit = "ea";
    public string Unit { get => _unit; set => Set(ref _unit, value); }

    private string _category = "";
    public string Category { get => _category; set => Set(ref _category, value); }

    private decimal _quantityOnHand;
    public decimal QuantityOnHand { get => _quantityOnHand; set => Set(ref _quantityOnHand, value); }

    private decimal _reorderPoint;
    public decimal ReorderPoint { get => _reorderPoint; set => Set(ref _reorderPoint, value); }

    private decimal _reorderQuantity;
    public decimal ReorderQuantity { get => _reorderQuantity; set => Set(ref _reorderQuantity, value); }

    private decimal _unitCost;
    public decimal UnitCost { get => _unitCost; set => Set(ref _unitCost, value); }

    public ObservableCollection<Vendor> Vendors { get; } = new();

    private Vendor? _selectedVendor;
    public Vendor? SelectedVendor { get => _selectedVendor; set => Set(ref _selectedVendor, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public string[] TypeOptions { get; } = Part.Types;
    private string _revision = "A";
    public string Revision { get => _revision; set => Set(ref _revision, value); }
    private string _partType = "Buy";
    public string PartType { get => _partType; set => Set(ref _partType, value); }
    private decimal _safetyStock;
    public decimal SafetyStock { get => _safetyStock; set => Set(ref _safetyStock, value); }
    private int _leadDays;
    public int LeadDays { get => _leadDays; set => Set(ref _leadDays, value); }
    private bool _active = true;
    public bool Active { get => _active; set => Set(ref _active, value); }
    private bool _lotTracked;
    public bool LotTracked { get => _lotTracked; set => Set(ref _lotTracked, value); }

    private string _stockSummary = "";
    public string StockSummary { get => _stockSummary; set => Set(ref _stockSummary, value); }
    private string _whereUsed = "";
    public string WhereUsed { get => _whereUsed; set => Set(ref _whereUsed, value); }
    public int? SavedId => _id;

    public ObservableCollection<InventoryTransaction> Transactions { get; } = new();
    public RelayCommand AdjustStockCommand { get; }

    public PartEditViewModel(int? id)
    {
        _id = id;
        RememberVersion<Part>(_id);

        using var db = new AppDbContext();
        foreach (var v in db.Vendors.OrderBy(v => v.Name))
            Vendors.Add(v);

        if (id is int partId)
        {
            var p = db.Parts.First(p => p.Id == partId);
            PartNumber = p.PartNumber;
            Name = p.Name;
            Description = p.Description;
            Unit = p.Unit;
            Category = p.Category;
            QuantityOnHand = p.QuantityOnHand;
            ReorderPoint = p.ReorderPoint;
            ReorderQuantity = p.ReorderQuantity;
            UnitCost = p.UnitCost;
            Notes = p.Notes;
            Revision = p.Revision;
            PartType = Part.Types.Contains(p.PartType) ? p.PartType : "Buy";
            SafetyStock = p.SafetyStock;
            LeadDays = p.LeadDays;
            Active = p.Active;
            LotTracked = p.LotTracked;
            if (p.VendorId is int vid) _selectedVendor = Vendors.FirstOrDefault(v => v.Id == vid);

        }
        RefreshStock();

        AdjustStockCommand = new RelayCommand(AdjustStock, () => IsSaved);
    }

    private void AdjustStock()
    {
        if (_id is not int partId) return;

        var win = new InventoryTransactionWindow(partId, null) { Owner = Application.Current.MainWindow };
        if (win.ShowDialog() != true) return;
        RefreshStock();
    }

    private void RefreshStock()
    {
        if (_id is not int partId) return;
        using var db = new AppDbContext();
        QuantityOnHand = db.Parts.First(p => p.Id == partId).QuantityOnHand;
        Transactions.Clear();
        foreach (var t in db.InventoryTransactions.Where(t => t.PartId == partId).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id))
            Transactions.Add(t);
        var calc = new StockCalculator(db);
        var s = calc.Get(partId, null);
        if (s != null)
            StockSummary = $"On hand {s.OnHand:0.###} ({s.LocationsText}) · allocated {s.Allocated:0.###} · available {s.Available:0.###} · on order {s.OnOrder:0.###} · avg cost {s.AvgCost:C} · value {s.Value:C}";
        var used = calc.WhereUsed(partId, null);
        WhereUsed = used.Count == 0 ? "Not used in any house part's bill of materials." : "Used in: " + string.Join(", ", used);
    }

    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(PartNumber) || string.IsNullOrWhiteSpace(Name)) return "Part number and name are required.";
        using var db = new AppDbContext();
        var n = PartNumber.Trim().ToLower();
        if (db.Parts.Any(p => p.Id != (_id ?? 0) && p.PartNumber.ToLower() == n) || db.HouseParts.Any(h => h.PartNumber.ToLower() == n))
            return "A part with that number already exists.";
        return null;
    }

    public bool Save()
    {
        using var db = new AppDbContext();
        Part entity = _id is int id ? db.Parts.First(p => p.Id == id) : new Part();
        if (!VersionOk(db, entity, "part")) return false;

        entity.PartNumber = PartNumber.Trim();
        entity.Name = Name.Trim();
        entity.Description = Description.Trim();
        entity.Unit = Unit.Trim();
        entity.Category = Category.Trim();
        entity.ReorderPoint = ReorderPoint;
        entity.ReorderQuantity = ReorderQuantity;
        entity.UnitCost = UnitCost;
        entity.VendorId = SelectedVendor?.Id;
        entity.Notes = Notes.Trim();
        entity.Revision = Revision.Trim();
        entity.PartType = PartType;
        entity.SafetyStock = SafetyStock;
        entity.LeadDays = LeadDays;
        entity.Active = Active;
        entity.LotTracked = LotTracked;

        bool wasNew = _id == null;
        if (wasNew)
        {
            entity.QuantityOnHand = QuantityOnHand; // starting quantity, set once on creation
            db.Parts.Add(entity);
        }

        db.SaveChanges(); VersionSaved(entity);
        if (wasNew) _id = entity.Id;

        AdjustStockCommand.RaiseCanExecuteChanged();
        RefreshStock();
        OnPropertyChanged(nameof(IsSaved));
        VersionSaved(entity);
        return true;
    }
}
