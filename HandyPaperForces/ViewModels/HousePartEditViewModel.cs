using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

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

            foreach (var b in h.BomItems)
                BomItems.Add(new BomItemViewModel
                {
                    Id = b.Id,
                    ComponentPart = b.ComponentPart,
                    ComponentHousePart = b.ComponentHousePart,
                    Quantity = b.Quantity
                });

            foreach (var t in db.InventoryTransactions.Where(t => t.HousePartId == housePartId).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id))
                Transactions.Add(t);
        }

        AddBomItemCommand = new RelayCommand(AddBomItem);
        EditBomItemCommand = new RelayCommand(EditBomItem, () => SelectedBomItem != null);
        RemoveBomItemCommand = new RelayCommand(() => { if (SelectedBomItem != null) BomItems.Remove(SelectedBomItem); }, () => SelectedBomItem != null);

        AdjustStockCommand = new RelayCommand(AdjustStock, () => IsSaved);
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

        var win = new StockAdjustmentWindow { Owner = Application.Current.MainWindow };
        if (win.ShowDialog() != true) return;

        InventoryTransactionService.Post(null, housePartId, win.Type, win.QuantityChange, win.Reference, win.Notes);

        using var db = new AppDbContext();
        var housePart = db.HouseParts.First(h => h.Id == housePartId);
        QuantityOnHand = housePart.QuantityOnHand;

        Transactions.Clear();
        foreach (var t in db.InventoryTransactions.Where(t => t.HousePartId == housePartId).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id))
            Transactions.Add(t);
    }

    public void Save()
    {
        using var db = new AppDbContext();
        HousePart entity = _id is int id
            ? db.HouseParts.Include(h => h.BomItems).First(h => h.Id == id)
            : new HousePart();

        entity.PartNumber = PartNumber.Trim();
        entity.Name = Name.Trim();
        entity.Description = Description.Trim();
        entity.Unit = Unit.Trim();
        entity.ReorderPoint = ReorderPoint;
        entity.ReorderQuantity = ReorderQuantity;
        entity.Notes = Notes.Trim();

        entity.BomItems.Clear();
        foreach (var b in BomItems)
            entity.BomItems.Add(new BomItem
            {
                ComponentPartId = b.ComponentPart?.Id,
                ComponentHousePartId = b.ComponentHousePart?.Id,
                Quantity = b.Quantity
            });

        bool wasNew = _id == null;
        if (wasNew)
        {
            entity.QuantityOnHand = QuantityOnHand;
            db.HouseParts.Add(entity);
        }

        db.SaveChanges();
        if (wasNew) _id = entity.Id;

        AdjustStockCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
    }
}
