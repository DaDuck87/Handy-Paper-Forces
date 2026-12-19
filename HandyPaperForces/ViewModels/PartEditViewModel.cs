using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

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

    public ObservableCollection<InventoryTransaction> Transactions { get; } = new();
    public RelayCommand AdjustStockCommand { get; }

    public PartEditViewModel(int? id)
    {
        _id = id;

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
            if (p.VendorId is int vid) _selectedVendor = Vendors.FirstOrDefault(v => v.Id == vid);

            foreach (var t in db.InventoryTransactions.Where(t => t.PartId == partId).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id))
                Transactions.Add(t);
        }

        AdjustStockCommand = new RelayCommand(AdjustStock, () => IsSaved);
    }

    private void AdjustStock()
    {
        if (_id is not int partId) return;

        var win = new StockAdjustmentWindow { Owner = Application.Current.MainWindow };
        if (win.ShowDialog() != true) return;

        InventoryTransactionService.Post(partId, null, win.Type, win.QuantityChange, win.Reference, win.Notes);

        using var db = new AppDbContext();
        var part = db.Parts.First(p => p.Id == partId);
        QuantityOnHand = part.QuantityOnHand;

        Transactions.Clear();
        foreach (var t in db.InventoryTransactions.Where(t => t.PartId == partId).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id))
            Transactions.Add(t);
    }

    public void Save()
    {
        using var db = new AppDbContext();
        Part entity = _id is int id ? db.Parts.First(p => p.Id == id) : new Part();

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

        bool wasNew = _id == null;
        if (wasNew)
        {
            entity.QuantityOnHand = QuantityOnHand; // starting quantity, set once on creation
            db.Parts.Add(entity);
        }

        db.SaveChanges();
        if (wasNew) _id = entity.Id;

        AdjustStockCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
    }
}
