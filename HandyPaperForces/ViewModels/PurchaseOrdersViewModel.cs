using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class PurchaseOrdersViewModel : ViewModelBase
{
    public ObservableCollection<PurchaseOrder> PurchaseOrders { get; } = new();

    private PurchaseOrder? _selected;
    public PurchaseOrder? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand CreateFromShortagesCommand { get; }

    public PurchaseOrdersViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        CreateFromShortagesCommand = new RelayCommand(CreateFromShortages);
        Reload();
    }

    public void Reload()
    {
        PurchaseOrders.Clear();
        using var db = new AppDbContext();
        foreach (var po in db.PurchaseOrders.Include(po => po.Vendor).Include(po => po.Items).OrderByDescending(po => po.Number))
            PurchaseOrders.Add(po);
    }

    private void New()
    {
        var win = new PurchaseOrderEditWindow(null);
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new PurchaseOrderEditWindow(Selected.Id);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete Purchase Order #{Selected.Number}? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.PurchaseOrders.Find(Selected.Id);
        if (entity != null)
        {
            db.PurchaseOrders.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }

    private void CreateFromShortages()
    {
        var created = PurchaseOrderService.CreateDraftPOsFromShortages();
        MessageBox.Show(
            created == 0
                ? "No parts are below their reorder point (or they have no vendor assigned)."
                : $"Created {created} draft purchase order(s) grouped by vendor.",
            "Reorder suggestions",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
        Reload();
    }
}
