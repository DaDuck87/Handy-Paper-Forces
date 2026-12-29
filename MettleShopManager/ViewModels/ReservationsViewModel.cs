using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class PartStockRow
{
    public Part Part { get; set; } = null!;
    public string Label => Part.ToString();
    public decimal OnHand => Part.QuantityOnHand;
    public decimal Reserved { get; set; }
    public decimal Available => OnHand - Reserved;
    public bool IsShort => Available < 0;
    public override string ToString() => $"{Label} ({Available:0.##} {Part.Unit} available)";
}

/// <summary>Material reservations: hold stock for a project so it isn't used elsewhere.</summary>
public class ReservationsViewModel : ViewModelBase
{
    public ObservableCollection<PartStockRow> Stock { get; } = new();
    public ObservableCollection<PartReservation> OpenReservations { get; } = new();
    public ObservableCollection<Project?> Projects { get; } = new();

    private PartReservation? _selected;
    public PartReservation? Selected { get => _selected; set => Set(ref _selected, value); }

    // Reserve form
    private PartStockRow? _reservePart;
    public PartStockRow? ReservePart { get => _reservePart; set => Set(ref _reservePart, value); }
    private string _reserveQty = "";
    public string ReserveQty { get => _reserveQty; set => Set(ref _reserveQty, value); }
    private Project? _reserveProject;
    public Project? ReserveProject { get => _reserveProject; set => Set(ref _reserveProject, value); }
    private string _reserveNotes = "";
    public string ReserveNotes { get => _reserveNotes; set => Set(ref _reserveNotes, value); }

    public int OpenCount => OpenReservations.Count;
    public int ShortCount => Stock.Count(s => s.IsShort);

    public RelayCommand ReserveCommand { get; }
    public RelayCommand ReleaseCommand { get; }

    public ReservationsViewModel()
    {
        ReserveCommand = new RelayCommand(Reserve);
        ReleaseCommand = new RelayCommand(Release, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        using var db = new AppDbContext();
        var open = db.PartReservations.Include(r => r.Part).Include(r => r.Project)
            .Where(r => r.Status == "Open").ToList();

        Stock.Clear();
        foreach (var p in db.Parts.ToList().OrderBy(p => p.PartNumber).ThenBy(p => p.Name))
            Stock.Add(new PartStockRow { Part = p, Reserved = open.Where(r => r.PartId == p.Id).Sum(r => r.Qty) });

        OpenReservations.Clear();
        foreach (var r in open.OrderByDescending(r => r.Date).ThenByDescending(r => r.Id)) OpenReservations.Add(r);

        if (Projects.Count == 0)
        {
            Projects.Add(null);
            foreach (var p in db.Projects.Where(p => p.Status != "Completed" && p.Status != "Cancelled").OrderBy(p => p.Name).ToList())
                Projects.Add(p);
        }
        OnPropertyChanged(nameof(OpenCount));
        OnPropertyChanged(nameof(ShortCount));
    }

    private void Reserve()
    {
        if (ReservePart == null || !decimal.TryParse(ReserveQty, out var qty) || qty <= 0)
        {
            MessageBox.Show("Choose a part and enter a quantity.", "Reserve a part", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (qty > ReservePart.Available)
        {
            MessageBox.Show($"Only {ReservePart.Available:0.##} {ReservePart.Part.Unit} available.", "Reserve a part",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        using var db = new AppDbContext();
        db.PartReservations.Add(new PartReservation
        {
            PartId = ReservePart.Part.Id,
            Qty = qty,
            ProjectId = ReserveProject?.Id,
            Notes = ReserveNotes.Trim(),
            Date = DateTime.Today,
        });
        db.SaveChanges();
        ReserveQty = "";
        ReserveNotes = "";
        var keepId = ReservePart.Part.Id;
        Reload();
        ReservePart = Stock.FirstOrDefault(s => s.Part.Id == keepId);
    }

    private void Release()
    {
        if (Selected == null) return;
        using var db = new AppDbContext();
        var r = db.PartReservations.Find(Selected.Id);
        if (r != null) { r.Status = "Released"; db.SaveChanges(); }
        Reload();
    }
}
