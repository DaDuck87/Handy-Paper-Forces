using System;
using System.Collections.ObjectModel;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class TimeEstimateEditViewModel : ViewModelBase
{
    private int? _id;
    public bool IsSaved => _id != null;

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    public ObservableCollection<Client> Clients { get; } = new();

    private Client? _selectedClient;
    public Client? SelectedClient { get => _selectedClient; set => Set(ref _selectedClient, value); }

    private decimal _laborRatePerHour;
    public decimal LaborRatePerHour
    {
        get => _laborRatePerHour;
        set { if (Set(ref _laborRatePerHour, value)) RecalcTotals(); }
    }

    private decimal _additionalLaborRatePerHour;
    public decimal AdditionalLaborRatePerHour
    {
        get => _additionalLaborRatePerHour;
        set { if (Set(ref _additionalLaborRatePerHour, value)) RecalcTotals(); }
    }

    private int _crewSize = 1;
    public int CrewSize
    {
        get => _crewSize;
        set { if (Set(ref _crewSize, Math.Max(1, value))) RecalcTotals(); }
    }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    // ---- Library picker (for adding new lines) ----
    public ObservableCollection<FabricationComponent> LibraryComponents { get; } = new();

    private FabricationComponent? _pickedComponent;
    public FabricationComponent? PickedComponent { get => _pickedComponent; set => Set(ref _pickedComponent, value); }

    private decimal _pickedQuantity = 1;
    public decimal PickedQuantity { get => _pickedQuantity; set => Set(ref _pickedQuantity, value); }

    // ---- Edit-mode items (drag-and-drop reorderable) ----
    public ObservableCollection<TimeEstimateItemEditViewModel> Items { get; } = new();

    private TimeEstimateItemEditViewModel? _selectedItem;
    public TimeEstimateItemEditViewModel? SelectedItem { get => _selectedItem; set => Set(ref _selectedItem, value); }

    // ---- Read-only results ----
    public ObservableCollection<TimeEstimateSummaryRow> ResultRows { get; } = new();

    private decimal _totalMinutes;
    public decimal TotalMinutes { get => _totalMinutes; set => Set(ref _totalMinutes, value); }
    public decimal TotalHours => TotalMinutes / 60m;
    public decimal TotalCost => TotalHours * (LaborRatePerHour + Math.Max(0, CrewSize - 1) * AdditionalLaborRatePerHour);

    public RelayCommand AddItemCommand { get; }

    // ---- System calculator (Signature, Perfect Fit, ...) ----
    public SystemCalculatorViewModel Calc { get; } = new();
    public decimal ManualHours => Items.Sum(i => i.TotalMinutes) / 60m;
    public RelayCommand AddToProjectCommand { get; }

    // Add a whole assembly's components at once.
    public ObservableCollection<Assembly> LibraryAssemblies { get; } = new();
    private Assembly? _pickedAssembly;
    public Assembly? PickedAssembly { get => _pickedAssembly; set => Set(ref _pickedAssembly, value); }
    private decimal _pickedAssemblyQty = 1;
    public decimal PickedAssemblyQty { get => _pickedAssemblyQty; set => Set(ref _pickedAssemblyQty, value); }
    public RelayCommand AddAssemblyCommand { get; }
    public RelayCommand RemoveItemCommand { get; }

    public TimeEstimateEditViewModel(int? id)
    {
        _id = id;
        RememberVersion<TimeEstimate>(_id);

        using var db = new AppDbContext();
        foreach (var c in db.Clients.OrderBy(c => c.Company))
            Clients.Add(c);
        foreach (var c in db.FabricationComponents.OrderBy(c => c.Group).ThenBy(c => c.Name))
            LibraryComponents.Add(c);

        if (id is int estId)
        {
            var e = db.TimeEstimates.Include(e => e.Items).First(e => e.Id == estId);
            Calc.Load(db, e);
            Name = e.Name;
            Date = e.Date;
            LaborRatePerHour = e.LaborRatePerHour;
            AdditionalLaborRatePerHour = e.AdditionalLaborRatePerHour;
            CrewSize = Math.Max(1, e.CrewSize);
            Notes = e.Notes;
            if (e.ClientId is int cid) _selectedClient = Clients.FirstOrDefault(c => c.Id == cid);

            foreach (var i in e.Items.OrderBy(i => i.SortOrder))
                Items.Add(new TimeEstimateItemEditViewModel
                {
                    Id = i.Id,
                    ComponentId = i.ComponentId,
                    Name = i.Name,
                    Group = i.Group,
                    Style = i.Style,
                    MinutesPerUnit = i.MinutesPerUnit,
                    Quantity = i.Quantity,
                    SortOrder = i.SortOrder
                });
        }
        else
        {
            // New estimate: start from the company's job labor rates (Settings > General).
            var co = db.Companies.FirstOrDefault();
            if (co != null)
            {
                LaborRatePerHour = co.LaborRate1;
                AdditionalLaborRatePerHour = co.LaborRate2;
            }
            Name = $"Estimate {DateTime.Today:yyyy-MM-dd}";
            Calc.Load(db, null);
        }

        AddItemCommand = new RelayCommand(AddItem, () => PickedComponent != null);
        Calc.Recalculated += RecalcTotals;
        AddToProjectCommand = new RelayCommand(() =>
        {
            var msg = Calc.AddToProject(Name, ManualHours);
            System.Windows.MessageBox.Show(msg, "Add to project schedule", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
        }, () => Calc.SelectedProject != null);
        foreach (var a in db.Assemblies.Include(a => a.Components).ThenInclude(c => c.Component).OrderBy(a => a.Name).ToList())
            LibraryAssemblies.Add(a);
        AddAssemblyCommand = new RelayCommand(AddAssembly, () => PickedAssembly != null);
        RemoveItemCommand = new RelayCommand(RemoveItem, () => SelectedItem != null);

        Items.CollectionChanged += (_, _) => RecalcTotals();
        RecalcTotals();
    }

    private void AddItem()
    {
        if (PickedComponent == null) return;
        var item = TimeEstimateItemEditViewModel.FromComponent(PickedComponent);
        item.Quantity = PickedQuantity <= 0 ? 1 : PickedQuantity;
        item.SortOrder = Items.Count;
        item.PropertyChanged += (_, _) => RecalcTotals();
        Items.Add(item);
        PickedQuantity = 1;
    }

    private void AddAssembly()
    {
        if (PickedAssembly == null) return;
        var qty = PickedAssemblyQty <= 0 ? 1 : PickedAssemblyQty;
        foreach (var c in PickedAssembly.Components.OrderBy(c => c.SortOrder))
        {
            if (c.Component == null) continue;
            var item = TimeEstimateItemEditViewModel.FromComponent(c.Component);
            item.Quantity = c.Quantity * qty;
            item.SortOrder = Items.Count;
            item.PropertyChanged += (_, _) => RecalcTotals();
            Items.Add(item);
        }
        PickedAssemblyQty = 1;
    }

    private void RemoveItem()
    {
        if (SelectedItem == null) return;
        Items.Remove(SelectedItem);
        Renumber();
    }

    /// <summary>Called by the view after a drag-and-drop reorder moves an item in the collection.</summary>
    public void Renumber()
    {
        for (int i = 0; i < Items.Count; i++)
            Items[i].SortOrder = i;
        RecalcTotals();
    }

    public void RecalcTotals()
    {
        TotalMinutes = Items.Sum(i => i.TotalMinutes) + Calc.TotalHours * 60m;
        OnPropertyChanged(nameof(TotalHours));
        OnPropertyChanged(nameof(TotalCost));
        OnPropertyChanged(nameof(ManualHours));

        ResultRows.Clear();
        if (Calc.Enabled)
            foreach (var (group, hours) in Calc.GroupHours())
                ResultRows.Add(new TimeEstimateSummaryRow
                {
                    Group = group,
                    Style = Calc.SelectedSystem?.Name ?? "System calculator",
                    TotalMinutes = hours * 60m
                });
        var groups = Items
            .GroupBy(i => (Group: i.Group, Style: i.Style))
            .OrderBy(g => g.Key.Group).ThenBy(g => g.Key.Style)
            .Select(g => new TimeEstimateSummaryRow
            {
                Group = string.IsNullOrWhiteSpace(g.Key.Group) ? "(Ungrouped)" : g.Key.Group,
                Style = g.Key.Style,
                TotalMinutes = g.Sum(i => i.TotalMinutes)
            });
        foreach (var row in groups)
            ResultRows.Add(row);
    }

    public bool Save()
    {
        using var db = new AppDbContext();
        TimeEstimate entity = _id is int id
            ? db.TimeEstimates.Include(e => e.Items).First(e => e.Id == id)
            : new TimeEstimate();
        if (!VersionOk(db, entity, "time estimate")) return false;

        entity.Name = Name.Trim();
        entity.Date = Date;
        entity.ClientId = SelectedClient?.Id;
        entity.LaborRatePerHour = LaborRatePerHour;
        entity.AdditionalLaborRatePerHour = AdditionalLaborRatePerHour;
        entity.CrewSize = CrewSize;
        entity.Notes = Notes.Trim();
        Calc.SaveInto(entity);

        entity.Items.Clear();
        foreach (var i in Items)
            entity.Items.Add(new TimeEstimateItem
            {
                ComponentId = i.ComponentId,
                Name = i.Name,
                Group = i.Group,
                Style = i.Style,
                MinutesPerUnit = i.MinutesPerUnit,
                Quantity = i.Quantity,
                SortOrder = i.SortOrder
            });

        bool wasNew = _id == null;
        if (wasNew) db.TimeEstimates.Add(entity);
        db.SaveChanges(); VersionSaved(entity);
        if (wasNew) _id = entity.Id;

        OnPropertyChanged(nameof(IsSaved));
        VersionSaved(entity);
        return true;
    }
}
