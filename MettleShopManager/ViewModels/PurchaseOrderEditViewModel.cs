using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class PurchaseOrderEditViewModel : ViewModelBase
{
    private int? _id;
    public bool IsSaved => _id != null;
    public int? SavedId => _id;

    public int Number { get; private set; }

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    private DateTime? _deliveryDate;
    public DateTime? DeliveryDate { get => _deliveryDate; set => Set(ref _deliveryDate, value); }
    public DateTime? ReceivedDate { get; private set; }

    public ObservableCollection<Vendor> Vendors { get; } = new();
    private Vendor? _selectedVendor;
    public Vendor? SelectedVendor { get => _selectedVendor; set { Set(ref _selectedVendor, value); OnPropertyChanged(nameof(VendorDetails)); } }
    public string VendorDetails => SelectedVendor == null ? "" :
        string.Join("  ·  ", new[] { SelectedVendor.Contact, SelectedVendor.Phone, SelectedVendor.Email, SelectedVendor.Address,
            string.IsNullOrWhiteSpace(SelectedVendor.Terms) ? "" : "Terms: " + SelectedVendor.Terms }.Where(x => !string.IsNullOrWhiteSpace(x)));

    public ObservableCollection<Project> Projects { get; } = new();
    private Project? _selectedProject;
    public Project? SelectedProject { get => _selectedProject; set => Set(ref _selectedProject, value); }

    public ObservableCollection<Part> Parts { get; } = new();
    public string[] Categories { get; } = ProjectSheetLine.Categories.Where(c => c != "Labor").ToArray();

    public string[] StatusOptions { get; } = PurchaseOrder.Statuses;
    private string _status = "Draft";
    public string Status { get => _status; set => Set(ref _status, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    private decimal _shipping;
    public decimal Shipping { get => _shipping; set { Set(ref _shipping, value); RecalcTotal(); } }

    public ObservableCollection<PurchaseOrderItemEditViewModel> Items { get; } = new();
    public decimal ItemsTotal => Items.Sum(i => i.Amount);
    public decimal Total => ItemsTotal + Shipping;

    // Vendor payments (each one is an expense tied to this PO)
    public ObservableCollection<Expense> Payments { get; } = new();
    public decimal Paid => Payments.Sum(p => p.Amount);
    public decimal Balance => Math.Max(0, Total - Paid);
    public string[] Methods { get; } = ExpenseEditViewModel.Methods;
    private DateTime _payDate = DateTime.Today;
    public DateTime PayDate { get => _payDate; set => Set(ref _payDate, value); }
    private string _payMethod = "Check";
    public string PayMethod { get => _payMethod; set => Set(ref _payMethod, value); }
    private string _payReference = "";
    public string PayReference { get => _payReference; set => Set(ref _payReference, value); }
    private decimal _payAmount;
    public decimal PayAmount { get => _payAmount; set => Set(ref _payAmount, value); }

    public RelayCommand AddItemCommand { get; }
    public RelayCommand RemoveItemCommand { get; }
    public RelayCommand ReceiveCommand { get; }
    public RelayCommand ReceiveAllCommand { get; }
    public RelayCommand RecordPaymentCommand { get; }

    private PurchaseOrderItemEditViewModel? _selectedItem;
    public PurchaseOrderItemEditViewModel? SelectedItem { get => _selectedItem; set => Set(ref _selectedItem, value); }

    public PurchaseOrderEditViewModel(int? id, int? presetVendorId = null, int? presetProjectId = null)
    {
        _id = id;
        RememberVersion<PurchaseOrder>(_id);

        using var db = new AppDbContext();
        foreach (var v in db.Vendors.OrderBy(v => v.Name)) Vendors.Add(v);
        foreach (var p in db.Parts.Where(p => p.Active).OrderBy(p => p.PartNumber)) Parts.Add(p);
        foreach (var p in db.Projects.OrderBy(p => p.Name)) Projects.Add(p);

        if (id is int poId)
        {
            var po = db.PurchaseOrders.Include(po => po.Items).ThenInclude(i => i.Part).First(po => po.Id == poId);
            Number = po.Number;
            _date = po.Date;
            _deliveryDate = po.DeliveryDate;
            ReceivedDate = po.ReceivedDate;
            _status = po.Status;
            _notes = po.Notes;
            _shipping = po.Shipping;
            if (po.VendorId is int vid) _selectedVendor = Vendors.FirstOrDefault(v => v.Id == vid);
            if (po.ProjectId is int pid) _selectedProject = Projects.FirstOrDefault(p => p.Id == pid);
            foreach (var i in po.Items)
            {
                if (i.Part != null && !Parts.Any(p => p.Id == i.Part.Id)) Parts.Add(i.Part);
                AddItem(new PurchaseOrderItemEditViewModel
                {
                    Id = i.Id, Part = i.Part != null ? Parts.First(p => p.Id == i.Part.Id) : null, Category = i.Category,
                    Description = i.Description, Qty = i.Qty, UnitCost = i.UnitCost, QtyReceived = i.QtyReceived,
                });
            }
            foreach (var e in db.Expenses.Where(e => e.PurchaseOrderId == poId).OrderBy(e => e.Date)) Payments.Add(e);
        }
        else
        {
            Number = DocNumbers.Next(db.UsedNumbers("PurchaseOrder"));
            if (presetVendorId is int pv) _selectedVendor = Vendors.FirstOrDefault(v => v.Id == pv);
            if (presetProjectId is int pp) _selectedProject = Projects.FirstOrDefault(p => p.Id == pp);
            if (_selectedVendor?.LeadDays > 0) _deliveryDate = DateTime.Today.AddDays(_selectedVendor.LeadDays);
        }

        AddItemCommand = new RelayCommand(() => AddItem(new PurchaseOrderItemEditViewModel { Qty = 1 }));
        RemoveItemCommand = new RelayCommand(() => { if (SelectedItem != null) { Items.Remove(SelectedItem); RecalcTotal(); } }, () => SelectedItem != null);
        ReceiveCommand = new RelayCommand(() => Receive(false), () => IsSaved && Items.Any(i => i.Remaining > 0));
        ReceiveAllCommand = new RelayCommand(() => Receive(true), () => IsSaved && Items.Any(i => i.Remaining > 0));
        RecordPaymentCommand = new RelayCommand(RecordPayment, () => IsSaved);
        Items.CollectionChanged += (_, _) => RecalcTotal();
    }

    private void AddItem(PurchaseOrderItemEditViewModel item)
    {
        item.Changed += RecalcTotal;
        Items.Add(item);
    }

    public void RecalcTotal()
    {
        OnPropertyChanged(nameof(ItemsTotal));
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(Balance));
    }

    public bool Save()
    {
        using var db = new AppDbContext();
        PurchaseOrder entity = _id is int id
            ? db.PurchaseOrders.Include(po => po.Items).First(po => po.Id == id)
            : new PurchaseOrder { Number = Number = NumberGuard.Free(Number, db.UsedNumbers("PurchaseOrder"), "Purchase order") };
        if (!VersionOk(db, entity, "purchase order")) return false;

        entity.Date = Date;
        entity.DeliveryDate = DeliveryDate;
        entity.VendorId = SelectedVendor?.Id;
        entity.ProjectId = SelectedProject?.Id;
        entity.Status = Status;
        entity.Notes = Notes.Trim();
        entity.Shipping = Shipping;
        entity.ReceivedDate = ReceivedDate;

        entity.Items.Clear();
        foreach (var i in Items)
            entity.Items.Add(new PurchaseOrderItem
            {
                PartId = i.Part?.Id, Category = i.Category, Description = i.Description.Trim(),
                Qty = i.Qty, UnitCost = i.UnitCost, QtyReceived = i.QtyReceived,
            });

        bool wasNew = _id == null;
        if (wasNew) db.PurchaseOrders.Add(entity);
        db.SaveChanges(); VersionSaved(entity);
        if (wasNew) _id = entity.Id;

        // Keep the project on payments already made against this PO in step.
        foreach (var e in db.Expenses.Where(e => e.PurchaseOrderId == entity.Id).ToList()) e.ProjectId = entity.ProjectId;
        db.SaveChanges();

        ReceiveCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
        VersionSaved(entity);
        return true;
    }

    /// <summary>Old app's receive panel: receive some or all of each line. Lines tied to a part go into
    /// stock (a Receipt at the PO's unit cost); the PO becomes Partially Received or Received.</summary>
    private void Receive(bool all)
    {
        var lines = Items.Where(i => i.Remaining > 0 && (all || i.ReceiveNow > 0)).ToList();
        if (lines.Count == 0)
        {
            MessageBox.Show("Enter how many of each item arrived in the \"Receive now\" column first.", "Receive items", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        // Save any edits first (this is where a "changed by someone else" question would come up).
        if (!Save()) return;

        // Never more than is still open on the line.
        var plan = lines.Select(i => (Line: i, Qty: all ? i.Remaining : Math.Min(i.ReceiveNow, i.Remaining))).Where(x => x.Qty > 0).ToList();
        var before = plan.Select(x => (x.Line, x.Line.QtyReceived, x.Line.ReceiveNow)).ToList();
        var (oldStatus, oldReceived) = (Status, ReceivedDate);
        var notes = new List<string>();
        try
        {
            // All-or-nothing: stock receipts, backorder fills and the PO's received quantities.
            AppDbContext.Batch(() =>
            {
                foreach (var (i, q) in plan)
                {
                    i.QtyReceived += q;
                    i.ReceiveNow = 0;
                    if (i.Part != null &&
                        InventoryTransactionService.Post(i.Part.Id, null, "Receipt", q, $"PO PO:{Number}", SelectedVendor?.Name ?? "", "MAIN", i.UnitCost, _id) is string n)
                        notes.Add($"{i.Part}: {n}");
                }
                var finished = Items.All(i => i.Remaining <= 0);
                Status = finished ? "Received" : "Partially Received";
                if (finished) ReceivedDate = DateTime.Today;
                if (!Save()) throw new OperationCanceledException();
            });
        }
        catch (Exception ex)
        {
            foreach (var (line, rec, now) in before) { line.QtyReceived = rec; line.ReceiveNow = now; }
            Status = oldStatus; ReceivedDate = oldReceived;
            if (ex is not OperationCanceledException)
                MessageBox.Show("Nothing was received (no stock was changed):\n\n" + ex.Message, "Receive items", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var done = Status == "Received";
        MessageBox.Show((done ? "All items received. Parts were added to stock." : "Items received. Parts were added to stock.") +
                        (notes.Count > 0 ? "\n\nBackorders filled from this delivery:\n" + string.Join("\n", notes) : ""),
            "Receive items", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static string ExpenseCategory(string poCategory) => poCategory switch
    {
        "Materials" => "Materials",
        "Subcontractors" => "Subcontractors",
        "Equipment" => "Tools & Equipment",
        "Permits" => "Permits",
        _ => "Other",
    };

    /// <summary>A vendor payment is recorded as an expense (shows in Expenses and the project's money out).</summary>
    private void RecordPayment()
    {
        if (PayAmount <= 0)
        {
            MessageBox.Show("Enter the amount paid.", "Record payment", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (!Save()) return;
        using var db = new AppDbContext();
        var e = new Expense
        {
            Date = PayDate, VendorId = SelectedVendor?.Id, VendorName = SelectedVendor?.Name ?? "",
            Category = ExpenseCategory(Items.FirstOrDefault()?.Category ?? "Materials"),
            Description = $"PO PO:{Number} payment", Amount = PayAmount, PaymentMethod = PayMethod, Reference = PayReference.Trim(),
            ProjectId = SelectedProject?.Id, PurchaseOrderId = _id, Markup = false,
        };
        db.Expenses.Add(e);
        db.SaveChanges();
        Payments.Add(e);
        PayAmount = 0;
        PayReference = "";
        OnPropertyChanged(nameof(Paid));
        OnPropertyChanged(nameof(Balance));
    }
}
