using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class HousePartEditViewModel : ViewModelBase
{
    private int? _id;
    public bool IsSaved => _id != null;
    public int? SavedId => _id;

    private string _partNumber = "";
    public string PartNumber { get => _partNumber; set => Set(ref _partNumber, value); }

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }

    private string _unit = "ea";
    public string Unit { get => _unit; set => Set(ref _unit, value); }

    private decimal _quantityOnHand;
    public decimal QuantityOnHand { get => _quantityOnHand; set => Set(ref _quantityOnHand, value); }

    private decimal _reorderPoint;
    public decimal ReorderPoint { get => _reorderPoint; set => Set(ref _reorderPoint, value); }

    private decimal _reorderQuantity;
    public decimal ReorderQuantity { get => _reorderQuantity; set => Set(ref _reorderQuantity, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    private string _revision = "A";
    public string Revision { get => _revision; set => Set(ref _revision, value); }
    private int _leadDays;
    public int LeadDays { get => _leadDays; set => Set(ref _leadDays, value); }
    private decimal _safetyStock;
    public decimal SafetyStock { get => _safetyStock; set => Set(ref _safetyStock, value); }
    private string _instructions = "";
    public string Instructions { get => _instructions; set => Set(ref _instructions, value); }
    private bool _active = true;
    public bool Active { get => _active; set => Set(ref _active, value); }

    private string _stockSummary = "";
    public string StockSummary { get => _stockSummary; set => Set(ref _stockSummary, value); }
    private decimal _rollCost;
    public decimal RollCost { get => _rollCost; set => Set(ref _rollCost, value); }
    private string _whereUsed = "";
    public string WhereUsed { get => _whereUsed; set => Set(ref _whereUsed, value); }

    // Explosion & shortages
    private decimal _buildQty = 1;
    public decimal BuildQty { get => _buildQty; set { Set(ref _buildQty, value); RefreshExplosion(); } }
    public ObservableCollection<ExplodeRow> Explosion { get; } = new();
    public ObservableCollection<ShortageRow> Needs { get; } = new();
    public bool HasShortages => Needs.Any(n => n.Short > 0);
    public RelayCommand OrderShortagesCommand { get; }

    // Make more / work orders for this part
    private decimal _makeQty;
    public decimal MakeQty { get => _makeQty; set => Set(ref _makeQty, value); }
    public RelayCommand MakeMoreCommand { get; }
    public ObservableCollection<WorkOrder> MakeOrders { get; } = new();

    public ObservableCollection<BomItemViewModel> BomItems { get; } = new();

    private BomItemViewModel? _selectedBomItem;
    public BomItemViewModel? SelectedBomItem { get => _selectedBomItem; set => Set(ref _selectedBomItem, value); }

    public RelayCommand AddBomItemCommand { get; }
    public RelayCommand EditBomItemCommand { get; }
    public RelayCommand RemoveBomItemCommand { get; }

    public ObservableCollection<InventoryTransaction> Transactions { get; } = new();
    public RelayCommand AdjustStockCommand { get; }

    public HousePartEditViewModel(int? id)
    {
        _id = id;
        RememberVersion<HousePart>(_id);

        using var db = new AppDbContext();

        if (id is int housePartId)
        {
            var h = db.HouseParts
                .Include(h => h.BomItems).ThenInclude(b => b.ComponentPart)
                .Include(h => h.BomItems).ThenInclude(b => b.ComponentHousePart)
                .First(h => h.Id == housePartId);

            PartNumber = h.PartNumber;
            Name = h.Name;
            Description = h.Description;
            Unit = h.Unit;
            QuantityOnHand = h.QuantityOnHand;
            ReorderPoint = h.ReorderPoint;
            ReorderQuantity = h.ReorderQuantity;
            Notes = h.Notes;
            Revision = h.Revision;
            LeadDays = h.LeadDays;
            SafetyStock = h.SafetyStock;
            Instructions = h.Instructions;
            Active = h.Active;

            foreach (var b in h.BomItems)
                BomItems.Add(new BomItemViewModel
                {
                    Id = b.Id,
                    ComponentPart = b.ComponentPart,
                    ComponentHousePart = b.ComponentHousePart,
                    Quantity = b.Quantity, ScrapPct = b.ScrapPct, Reference = b.Reference, Note = b.Note,
                });
        }
        RefreshStock();

        AddBomItemCommand = new RelayCommand(AddBomItem);
        EditBomItemCommand = new RelayCommand(EditBomItem, () => SelectedBomItem != null);
        RemoveBomItemCommand = new RelayCommand(() => { if (SelectedBomItem != null) BomItems.Remove(SelectedBomItem); }, () => SelectedBomItem != null);

        AdjustStockCommand = new RelayCommand(AdjustStock, () => IsSaved);
        MakeMoreCommand = new RelayCommand(MakeMore, () => IsSaved);
        OrderShortagesCommand = new RelayCommand(OrderShortages, () => IsSaved);
    }

    private void RefreshStock()
    {
        if (_id is not int hid) return;
        using var db = new AppDbContext();
        QuantityOnHand = db.HouseParts.First(h => h.Id == hid).QuantityOnHand;
        Transactions.Clear();
        foreach (var t in db.InventoryTransactions.Where(t => t.HousePartId == hid).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id))
            Transactions.Add(t);
        MakeOrders.Clear();
        foreach (var w in db.WorkOrders.Where(w => w.MakeHousePartId == hid).OrderByDescending(w => w.Number)) MakeOrders.Add(w);
        var calc = new StockCalculator(db);
        var s = calc.Get(null, hid);
        if (s != null)
            StockSummary = $"On hand {s.OnHand:0.###} ({s.LocationsText}) · available {s.Available:0.###} · being made {s.OnOrder:0.###} · value {s.Value:C}";
        RollCost = calc.RollCost(hid);
        var used = calc.WhereUsed(null, hid);
        WhereUsed = used.Count == 0 ? "" : "Used in: " + string.Join(", ", used);
        RefreshExplosion(calc);
    }

    private void RefreshExplosion(StockCalculator? calc = null)
    {
        Explosion.Clear();
        Needs.Clear();
        if (_id is not int hid || BuildQty <= 0) { OnPropertyChanged(nameof(HasShortages)); return; }
        if (calc == null) { using var db = new AppDbContext(); calc = new StockCalculator(db); }
        foreach (var r in calc.Explode(hid, BuildQty)) Explosion.Add(r);
        foreach (var n in calc.Needs(hid, BuildQty)) Needs.Add(n);
        OnPropertyChanged(nameof(HasShortages));
    }

    private void OrderShortages()
    {
        var items = Needs.Where(n => n.Short > 0).Select(n => (n.Item, Math.Ceiling(n.Short))).ToList();
        if (items.Count == 0) { MessageBox.Show("Nothing is short for that build quantity.", "Shortages"); return; }
        MessageBox.Show(PurchaseOrderService.CreateFromShortages(items, $"Shortages for building {BuildQty:0.##} x {PartNumber}"),
            "Shortages", MessageBoxButton.OK, MessageBoxImage.Information);
        RefreshStock();
    }

    private void MakeMore()
    {
        if (_id is not int hid) return;
        if (MakeQty <= 0) { MessageBox.Show("Enter how many to make.", "Make more"); return; }
        using (var db = new AppDbContext())
        {
            var wo = PurchaseOrderService.MakeWorkOrder(db, hid, MakeQty);
            db.SaveChanges();
            MessageBox.Show($"Work order WO:{wo.Number} was created. Complete it to add the parts to stock.", "Make more",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        MakeQty = 0;
        RefreshStock();
    }

    private void AddBomItem()
    {
        var item = new BomItemViewModel();
        var win = new BomItemEditWindow(item, _id) { Owner = Application.Current.MainWindow };
        if (win.ShowDialog() == true) BomItems.Add(item);
    }

    private void EditBomItem()
    {
        if (SelectedBomItem == null) return;
        var win = new BomItemEditWindow(SelectedBomItem, _id) { Owner = Application.Current.MainWindow };
        win.ShowDialog();
    }

    private void AdjustStock()
    {
        if (_id is not int housePartId) return;

        var win = new InventoryTransactionWindow(null, housePartId) { Owner = Application.Current.MainWindow };
        if (win.ShowDialog() != true) return;
        RefreshStock();
    }

    public bool Save()
    {
        using var db = new AppDbContext();
        HousePart entity = _id is int id
            ? db.HouseParts.Include(h => h.BomItems).First(h => h.Id == id)
            : new HousePart();
        if (!VersionOk(db, entity, "house part")) return false;

        entity.PartNumber = PartNumber.Trim();
        entity.Name = Name.Trim();
        entity.Description = Description.Trim();
        entity.Unit = Unit.Trim();
        entity.ReorderPoint = ReorderPoint;
        entity.ReorderQuantity = ReorderQuantity;
        entity.Notes = Notes.Trim();
        entity.Revision = Revision.Trim();
        entity.LeadDays = LeadDays;
        entity.SafetyStock = SafetyStock;
        entity.Instructions = Instructions;
        entity.Active = Active;

        entity.BomItems.Clear();
        foreach (var b in BomItems)
            entity.BomItems.Add(new BomItem
            {
                ComponentPartId = b.ComponentPart?.Id,
                ComponentHousePartId = b.ComponentHousePart?.Id,
                Quantity = b.Quantity, ScrapPct = b.ScrapPct, Reference = b.Reference, Note = b.Note,
            });

        bool wasNew = _id == null;
        if (wasNew)
        {
            entity.QuantityOnHand = QuantityOnHand;
            db.HouseParts.Add(entity);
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
