using System;
using MettleShopManager.Services;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

/// <summary>A vendor with its purchasing figures (old app's vendor list / vendor page).</summary>
public class VendorRow
{
    public Vendor Vendor { get; init; } = null!;
    public string Name => Vendor.Name;
    public string Code => Vendor.Code;
    public string Contact => Vendor.Contact;
    public string ContactLine => string.Join(" · ", new[] { Vendor.Phone, Vendor.Email }.Where(x => !string.IsNullOrWhiteSpace(x)));
    public string Terms => Vendor.Terms;
    public List<PurchaseOrder> Pos { get; init; } = new();
    public List<Expense> Payments { get; init; } = new();
    public Dictionary<int, decimal> PaidByPo { get; init; } = new();
    public int PoCount => Pos.Count;
    public decimal Ordered => Pos.Where(o => o.Status != "Cancelled").Sum(o => o.Total);
    public decimal Paid => Payments.Sum(e => e.Amount);
    public decimal Owed => Pos.Where(o => o.Status != "Cancelled").Sum(o => Math.Max(0, o.Total - (PaidByPo.TryGetValue(o.Id, out var p) ? p : 0)));
    public int? OnTimePct
    {
        get
        {
            var rec = Pos.Where(o => (o.Status == "Received" || o.Status == "Closed") && o.ReceivedDate != null && o.DeliveryDate != null).ToList();
            return rec.Count == 0 ? null : (int)Math.Round(100.0 * rec.Count(o => o.ReceivedDate!.Value.Date <= o.DeliveryDate!.Value.Date) / rec.Count);
        }
    }
    public string OnTimeText => OnTimePct is int p ? p + "%" : "—";
    public string Rating => Vendor.Quality > 0 ? $"{Vendor.Quality}/5" : "—";
    public string ApprovedText => Vendor.Approved ? "Yes" : "No";

    public static List<VendorRow> Build(AppDbContext db, int? onlyVendorId = null)
    {
        var vendors = db.Vendors.Where(v => onlyVendorId == null || v.Id == onlyVendorId).OrderBy(v => v.Name).ToList();
        var pos = db.PurchaseOrders.Include(o => o.Items).Include(o => o.Project).ToList();
        var exps = db.Expenses.ToList();
        var paidByPo = exps.Where(e => e.PurchaseOrderId != null).GroupBy(e => e.PurchaseOrderId!.Value).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));
        return vendors.Select(v =>
        {
            var mine = pos.Where(o => o.VendorId == v.Id).OrderByDescending(o => o.Date).ToList();
            var ids = mine.Select(o => o.Id).ToHashSet();
            var key = v.Name.Trim().ToLowerInvariant();
            var pays = exps.Where(e => e.VendorId == v.Id || (e.PurchaseOrderId is int p && ids.Contains(p))
                                       || (e.VendorId == null && e.VendorName.Trim().ToLowerInvariant() == key && key.Length > 0))
                .OrderByDescending(e => e.Date).ToList();
            return new VendorRow { Vendor = v, Pos = mine, Payments = pays, PaidByPo = paidByPo };
        }).ToList();
    }
}

public class VendorsViewModel : ViewModelBase
{
    private List<VendorRow> _all = new();
    public ObservableCollection<VendorRow> Vendors { get; } = new();

    private VendorRow? _selected;
    public VendorRow? Selected { get => _selected; set => Set(ref _selected, value); }

    private string _search = "";
    public string Search { get => _search; set { Set(ref _search, value); Filter(); } }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand ViewCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public VendorsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        ViewCommand = new RelayCommand(View, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        using var db = new AppDbContext();
        _all = VendorRow.Build(db);
        Filter();
    }

    private void Filter()
    {
        Vendors.Clear();
        var q = (Search ?? "").Trim().ToLowerInvariant();
        foreach (var r in _all.Where(r => q.Length == 0 ||
                     $"{r.Vendor.Name} {r.Vendor.Contact} {r.Vendor.Code} {r.Vendor.Phone} {r.Vendor.Email} {r.Vendor.Address}".ToLowerInvariant().Contains(q)))
            Vendors.Add(r);
    }

    private void New()
    {
        var win = new VendorEditWindow(new Vendor()) { Owner = Application.Current.MainWindow };
        if (win.ShowRecord() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new VendorEditWindow(Selected.Vendor) { Owner = Application.Current.MainWindow };
        if (win.ShowRecord() == true) Reload();
    }

    public void View()
    {
        if (Selected == null) return;
        new VendorDetailWindow(Selected.Vendor.Id) { Owner = Application.Current.MainWindow }.ShowRecord();
        Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete vendor \"{Selected.Name}\"? Their purchase orders and payments stay. It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete vendor", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Vendors.Find(Selected.Vendor.Id);
        if (entity != null)
        {
            db.Vendors.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
