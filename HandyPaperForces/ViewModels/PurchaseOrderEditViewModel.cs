using System;
using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class PurchaseOrderEditViewModel : ViewModelBase
{
    private int? _id;
    public bool IsSaved => _id != null;

    public int Number { get; }

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    public ObservableCollection<Vendor> Vendors { get; } = new();

    private Vendor? _selectedVendor;
    public Vendor? SelectedVendor { get => _selectedVendor; set => Set(ref _selectedVendor, value); }

    public ObservableCollection<Part> Parts { get; } = new();

    public string[] StatusOptions { get; } = { "Draft", "Sent", "Received" };

    private string _status = "Draft";
    public string Status { get => _status; set => Set(ref _status, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public ObservableCollection<PurchaseOrderItemEditViewModel> Items { get; } = new();
    public decimal Total => Items.Sum(i => i.Amount);

    public RelayCommand AddItemCommand { get; }
    public RelayCommand RemoveItemCommand { get; }
    public RelayCommand ReceiveCommand { get; }

    private PurchaseOrderItemEditViewModel? _selectedItem;
    public PurchaseOrderItemEditViewModel? SelectedItem { get => _selectedItem; set => Set(ref _selectedItem, value); }

    public PurchaseOrderEditViewModel(int? id)
    {
        _id = id;

        using var db = new AppDbContext();
        foreach (var v in db.Vendors.OrderBy(v => v.Name))
            Vendors.Add(v);
        foreach (var p in db.Parts.OrderBy(p => p.PartNumber))
            Parts.Add(p);

        if (id is int poId)
        {
            var po = db.PurchaseOrders.Include(po => po.Items).ThenInclude(i => i.Part).First(po => po.Id == poId);
            Number = po.Number;
            Date = po.Date;
            Status = po.Status;
            Notes = po.Notes;
            if (po.VendorId is int vid) _selectedVendor = Vendors.FirstOrDefault(v => v.Id == vid);

            foreach (var i in po.Items)
                Items.Add(new PurchaseOrderItemEditViewModel { Id = i.Id, Part = i.Part, Description = i.Description, Qty = i.Qty, UnitCost = i.UnitCost });
        }
        else
        {
            var max = db.PurchaseOrders.Select(po => (int?)po.Number).Max() ?? 4999;
            Number = max + 1;
        }

        AddItemCommand = new RelayCommand(() => Items.Add(new PurchaseOrderItemEditViewModel { Qty = 1 }));
        RemoveItemCommand = new RelayCommand(() => { if (SelectedItem != null) Items.Remove(SelectedItem); }, () => SelectedItem != null);
        ReceiveCommand = new RelayCommand(MarkReceived, () => IsSaved && Status != "Received");

        Items.CollectionChanged += (_, _) => OnPropertyChanged(nameof(Total));
    }

    public void RecalcTotal() => OnPropertyChanged(nameof(Total));

    public void Save()
    {
        using var db = new AppDbContext();
        PurchaseOrder entity = _id is int id
            ? db.PurchaseOrders.Include(po => po.Items).First(po => po.Id == id)
            : new PurchaseOrder { Number = Number };

        entity.Date = Date;
        entity.VendorId = SelectedVendor?.Id;
        entity.Status = Status;
        entity.Notes = Notes.Trim();

        entity.Items.Clear();
        foreach (var i in Items)
            entity.Items.Add(new PurchaseOrderItem
            {
                PartId = i.Part?.Id,
                Description = i.Description.Trim(),
                Qty = i.Qty,
                UnitCost = i.UnitCost
            });

        bool wasNew = _id == null;
        if (wasNew) db.PurchaseOrders.Add(entity);
        db.SaveChanges();
        if (wasNew) _id = entity.Id;

        ReceiveCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
    }

    /// <summary>
    /// Marks the PO received and posts a "Receive" stock transaction for each line that's
    /// tied to a real Part, bringing inventory up to date in one step.
    /// </summary>
    private void MarkReceived()
    {
        Status = "Received";
        Save();

        foreach (var i in Items.Where(i => i.Part != null))
            InventoryTransactionService.Post(i.Part!.Id, null, "Receive", i.Qty, $"PO #{Number}", "Marked received from purchase order.");
    }
}
