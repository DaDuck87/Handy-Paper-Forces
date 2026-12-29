using System;
using MettleShopManager.Services;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class RfqsViewModel : ViewModelBase
{
    public ObservableCollection<Rfq> Rfqs { get; } = new();
    private Rfq? _selected;
    public Rfq? Selected { get => _selected; set => Set(ref _selected, value); }
    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public RfqsViewModel()
    {
        NewCommand = new RelayCommand(() => { if (new RfqEditWindow(null) { Owner = Application.Current.MainWindow }.ShowRecord() == true) Reload(); });
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Rfqs.Clear();
        using var db = new AppDbContext();
        foreach (var r in db.Rfqs.Include(r => r.Project).Include(r => r.Vendors).OrderByDescending(r => r.Number).ToList())
            Rfqs.Add(r);
    }

    public void Edit()
    {
        if (Selected == null) return;
        if (new RfqEditWindow(Selected.Id) { Owner = Application.Current.MainWindow }.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        if (MessageBox.Show($"Delete RFQ:{Selected.Number}? It goes to the trash for 30 days.", "Delete RFQ",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        using var db = new AppDbContext();
        var e = db.Rfqs.Find(Selected.Id);
        if (e != null) { db.Rfqs.Remove(e); db.SaveChanges(); }
        Reload();
    }
}

public class RfqEditViewModel : ViewModelBase
{
    private int? _id;
    public int Number { get; private set; }

    private string _subject = "";
    public string Subject { get => _subject; set => Set(ref _subject, value); }
    private string _scope = "";
    public string Scope { get => _scope; set => Set(ref _scope, value); }
    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }
    private DateTime? _due;
    public DateTime? Due { get => _due; set => Set(ref _due, value); }
    public string[] StatusOptions { get; } = { "Draft", "Sent", "Quotes in", "Awarded", "Closed" };
    private string _status = "Draft";
    public string Status { get => _status; set => Set(ref _status, value); }
    private int? _poNumber;
    public int? PurchaseOrderNumber { get => _poNumber; set { Set(ref _poNumber, value); OnPropertyChanged(nameof(PoNotice)); } }
    public string PoNotice => PurchaseOrderNumber is int n ? $"Purchase order PO:{n} was created from this RFQ." : "";

    public ObservableCollection<Project?> Projects { get; } = new();
    private Project? _selectedProject;
    public Project? SelectedProject { get => _selectedProject; set => Set(ref _selectedProject, value); }

    public ObservableCollection<Vendor> SavedVendors { get; } = new();
    private Vendor? _vendorToAdd;
    public Vendor? VendorToAdd { get => _vendorToAdd; set => Set(ref _vendorToAdd, value); }

    public string[] VendorStatusOptions { get; } = { "Invited", "Quoted", "Declined" };
    public ObservableCollection<RfqItem> Items { get; } = new();
    public ObservableCollection<RfqVendor> Vendors { get; } = new();
    private RfqItem? _selectedItem;
    public RfqItem? SelectedItem { get => _selectedItem; set => Set(ref _selectedItem, value); }
    private RfqVendor? _selectedVendor;
    public RfqVendor? SelectedVendor { get => _selectedVendor; set => Set(ref _selectedVendor, value); }

    public string QuoteSummary
    {
        get
        {
            var q = Vendors.Where(v => v.Quote > 0).ToList();
            if (q.Count == 0) return "No quotes yet.";
            var low = q.OrderBy(v => v.Quote).First();
            var aw = Vendors.FirstOrDefault(v => v.Awarded);
            return $"{q.Count} of {Vendors.Count} quoted · lowest {low.Quote:C} ({low.Name})" + (aw != null ? $" · awarded to {aw.Name}" : "");
        }
    }

    public RelayCommand AddItemCommand { get; }
    public RelayCommand RemoveItemCommand { get; }
    public RelayCommand AddVendorCommand { get; }
    public RelayCommand AddSavedVendorCommand { get; }
    public RelayCommand RemoveVendorCommand { get; }
    public RelayCommand AwardCommand { get; }
    public RelayCommand CreatePoCommand { get; }

    /// <summary>Set by the window so pending grid edits are committed before the list is rebuilt.</summary>
    public Action? CommitGridEdits { get; set; }

    public RfqEditViewModel(int? id)
    {
        _id = id;
        RememberVersion<Rfq>(_id);
        using var db = new AppDbContext();
        Projects.Add(null);
        foreach (var p in db.Projects.OrderBy(p => p.Name).ToList()) Projects.Add(p);
        foreach (var v in db.Vendors.OrderBy(v => v.Name).ToList()) SavedVendors.Add(v);

        if (id is int rid)
        {
            var r = db.Rfqs.Include(x => x.Items).Include(x => x.Vendors).AsNoTracking().First(x => x.Id == rid);
            Number = r.Number; Subject = r.Subject; Scope = r.Scope; Date = r.Date; Due = r.Due;
            Status = r.Status; PurchaseOrderNumber = r.PurchaseOrderNumber;
            if (r.ProjectId is int pid) _selectedProject = Projects.FirstOrDefault(p => p?.Id == pid);
            foreach (var i in r.Items.OrderBy(i => i.Id)) { i.Rfq = null; Items.Add(i); }
            foreach (var v in r.Vendors.OrderBy(v => v.Id)) { v.Rfq = null; Vendors.Add(v); }
        }
        else
        {
            Number = DocNumbers.Next(db.UsedNumbers("Rfq"));
            Items.Add(new RfqItem());
        }

        AddItemCommand = new RelayCommand(() => Items.Add(new RfqItem()));
        RemoveItemCommand = new RelayCommand(() => { if (SelectedItem != null) Items.Remove(SelectedItem); }, () => SelectedItem != null);
        AddVendorCommand = new RelayCommand(() => { Vendors.Add(new RfqVendor()); OnPropertyChanged(nameof(QuoteSummary)); });
        AddSavedVendorCommand = new RelayCommand(() =>
        {
            if (VendorToAdd == null) return;
            Vendors.Add(new RfqVendor { VendorId = VendorToAdd.Id, Name = VendorToAdd.Name, Email = VendorToAdd.Email, Phone = VendorToAdd.Phone });
            OnPropertyChanged(nameof(QuoteSummary));
        }, () => VendorToAdd != null);
        RemoveVendorCommand = new RelayCommand(() => { if (SelectedVendor != null) Vendors.Remove(SelectedVendor); OnPropertyChanged(nameof(QuoteSummary)); }, () => SelectedVendor != null);
        AwardCommand = new RelayCommand(() =>
        {
            if (SelectedVendor == null) return;
            CommitGridEdits?.Invoke();
            var was = SelectedVendor.Awarded;
            foreach (var v in Vendors) v.Awarded = false;
            SelectedVendor.Awarded = !was;
            if (!was) Status = "Awarded";
            RefreshVendors();
        }, () => SelectedVendor != null);
        CreatePoCommand = new RelayCommand(CreatePo, () => Vendors.Any(v => v.Awarded) && PurchaseOrderNumber == null);
    }

    public void RefreshSummary() => OnPropertyChanged(nameof(QuoteSummary));

    public void RefreshVendors()
    {
        var sel = SelectedVendor;
        var list = Vendors.ToList();
        Vendors.Clear();
        foreach (var v in list) Vendors.Add(v);
        SelectedVendor = sel;
        OnPropertyChanged(nameof(QuoteSummary));
    }

    public int Save()
    {
        using var db = new AppDbContext();
        Rfq e = _id is int id ? db.Rfqs.Include(r => r.Items).Include(r => r.Vendors).First(r => r.Id == id) : new Rfq();
        if (!VersionOk(db, e, "RFQ")) return 0;
        if (_id == null) Number = Services.NumberGuard.Free(Number, db.UsedNumbers("Rfq"), "RFQ");
        e.Number = Number; e.Subject = Subject.Trim(); e.Scope = Scope.Trim(); e.Date = Date; e.Due = Due;
        e.Status = Status; e.ProjectId = SelectedProject?.Id; e.PurchaseOrderNumber = PurchaseOrderNumber;
        e.Items.Clear();
        foreach (var i in Items.Where(i => !string.IsNullOrWhiteSpace(i.Description)))
            e.Items.Add(new RfqItem { Description = i.Description.Trim(), Qty = i.Qty, Unit = i.Unit });
        e.Vendors.Clear();
        foreach (var v in Vendors.Where(v => !string.IsNullOrWhiteSpace(v.Name)))
            e.Vendors.Add(new RfqVendor { VendorId = v.VendorId, Name = v.Name.Trim(), Email = v.Email, Phone = v.Phone, Status = v.Status, Quote = v.Quote, Notes = v.Notes, Awarded = v.Awarded });
        if (_id == null) db.Rfqs.Add(e);
        db.SaveChanges();
        VersionSaved(e);
        _id = e.Id;
        return e.Id;
    }

    private void CreatePo()
    {
        var aw = Vendors.FirstOrDefault(v => v.Awarded);
        if (aw == null) return;
        using var db = new AppDbContext();
        var vendorId = aw.VendorId;
        if (vendorId == null)
        {
            var match = db.Vendors.FirstOrDefault(v => v.Name == aw.Name);
            if (match == null)
            {
                match = new Vendor { Name = aw.Name, Email = aw.Email, Phone = aw.Phone };
                db.Vendors.Add(match);
                db.SaveChanges();
            }
            vendorId = match.Id;
        }
        var po = new PurchaseOrder
        {
            Number = DocNumbers.Next(db.UsedNumbers("PurchaseOrder")),
            VendorId = vendorId,
            ProjectId = SelectedProject?.Id,   // old app's makePO keeps the RFQ's project
            Notes = $"From RFQ:{Number}: {Subject}",
        };
        if (aw.Quote > 0)
            po.Items.Add(new PurchaseOrderItem { Description = $"Per quote: {(string.IsNullOrWhiteSpace(Subject) ? "RFQ #" + Number : Subject)}", Qty = 1, UnitCost = aw.Quote });
        else
            foreach (var i in Items.Where(i => !string.IsNullOrWhiteSpace(i.Description)))
                po.Items.Add(new PurchaseOrderItem { Description = i.Description, Qty = i.Qty });
        db.PurchaseOrders.Add(po);
        db.SaveChanges();
        PurchaseOrderNumber = po.Number;
        Status = "Awarded";
        MessageBox.Show($"Purchase order PO:{po.Number} was created. Open it under Purchase Orders to finish it. Click Save to keep this RFQ's changes.",
            "Purchase order created", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
