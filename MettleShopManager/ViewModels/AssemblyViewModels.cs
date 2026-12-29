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

public class AssembliesViewModel : ViewModelBase
{
    public ObservableCollection<Assembly> Assemblies { get; } = new();
    private Assembly? _selected;
    public Assembly? Selected { get => _selected; set => Set(ref _selected, value); }
    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DuplicateCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public AssembliesViewModel()
    {
        NewCommand = new RelayCommand(() => { if (new AssemblyEditWindow(null) { Owner = Application.Current.MainWindow }.ShowRecord() == true) Reload(); });
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DuplicateCommand = new RelayCommand(Duplicate, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Assemblies.Clear();
        using var db = new AppDbContext();
        foreach (var a in db.Assemblies.Include(a => a.Components).ThenInclude(c => c.Component).Include(a => a.Tasks)
                     .OrderBy(a => a.Name).ToList())
            Assemblies.Add(a);
    }

    public void Edit()
    {
        if (Selected == null) return;
        if (new AssemblyEditWindow(Selected.Id) { Owner = Application.Current.MainWindow }.ShowRecord() == true) Reload();
    }

    private void Duplicate()
    {
        if (Selected == null) return;
        using var db = new AppDbContext();
        var src = db.Assemblies.Include(a => a.Components).Include(a => a.Tasks).Include(a => a.SubAssemblies).Include(a => a.Hardware).AsNoTracking().First(a => a.Id == Selected.Id);
        var copy = new Assembly { Name = src.Name + " (copy)", Description = src.Description, Notes = src.Notes };
        foreach (var c in src.Components) copy.Components.Add(new AssemblyComponent { ComponentId = c.ComponentId, Quantity = c.Quantity, SortOrder = c.SortOrder });
        foreach (var t in src.Tasks) copy.Tasks.Add(new AssemblyTask { Name = t.Name, HoursPerAssembly = t.HoursPerAssembly, SortOrder = t.SortOrder });
        foreach (var s in src.SubAssemblies) copy.SubAssemblies.Add(new AssemblyChild { ChildAssemblyId = s.ChildAssemblyId, Quantity = s.Quantity, SortOrder = s.SortOrder });
        foreach (var h in src.Hardware) copy.Hardware.Add(new AssemblyHardware { PartId = h.PartId, Quantity = h.Quantity, SortOrder = h.SortOrder });
        db.Assemblies.Add(copy);
        db.SaveChanges();
        Reload();
        Selected = Assemblies.FirstOrDefault(a => a.Id == copy.Id);
    }

    private void Delete()
    {
        if (Selected == null) return;
        if (MessageBox.Show($"Delete assembly \"{Selected.Name}\"? Projects that already use it keep their copy. It goes to the trash for 30 days.",
                "Delete assembly", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        using var db = new AppDbContext();
        var e = db.Assemblies.Find(Selected.Id);
        if (e != null) { db.Assemblies.Remove(e); db.SaveChanges(); }
        Reload();
    }
}

public class AssemblyComponentRow : ViewModelBase
{
    public FabricationComponent Component { get; init; } = null!;
    public string Name => Component.Name;
    public string Group => Component.Group;
    public string Style => Component.Style;
    public decimal MinutesPerUnit => Component.MinutesPerUnit;
    private decimal _quantity = 1;
    public decimal Quantity
    {
        get => _quantity;
        set { if (Set(ref _quantity, value)) { OnPropertyChanged(nameof(TotalMinutes)); Changed?.Invoke(); } }
    }
    public decimal TotalMinutes => MinutesPerUnit * Quantity;
    public Action? Changed { get; set; }
}

public class AssemblyTaskRow : ViewModelBase
{
    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }
    private decimal _hours = 1;
    public decimal HoursPerAssembly
    {
        get => _hours;
        set { if (Set(ref _hours, value)) { OnPropertyChanged(nameof(DaysPerAssembly)); Changed?.Invoke(); } }
    }
    public int DaysPerAssembly => ShopCalendar.DaysForHours(HoursPerAssembly);
    public Action? Changed { get; set; }
}

public class AssemblyEditViewModel : ViewModelBase
{
    private readonly int? _id;
    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }
    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }
    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public ObservableCollection<FabricationComponent> Library { get; } = new();
    private FabricationComponent? _picked;
    public FabricationComponent? PickedComponent { get => _picked; set => Set(ref _picked, value); }
    private decimal _pickedQty = 1;
    public decimal PickedQuantity { get => _pickedQty; set => Set(ref _pickedQty, value); }

    public ObservableCollection<AssemblyComponentRow> Components { get; } = new();
    private AssemblyComponentRow? _selectedComponent;
    public AssemblyComponentRow? SelectedComponent { get => _selectedComponent; set => Set(ref _selectedComponent, value); }

    public ObservableCollection<AssemblyTaskRow> Tasks { get; } = new();

    // Assemblies inside this one.
    public class SubRow : ViewModelBase
    {
        public int AssemblyId { get; init; }
        public string Name { get; init; } = "";
        private decimal _quantity = 1;
        public decimal Quantity { get => _quantity; set => Set(ref _quantity, value <= 0 ? 1 : value); }
    }
    public ObservableCollection<Assembly> OtherAssemblies { get; } = new();
    private Assembly? _pickedSub;
    public Assembly? PickedSub { get => _pickedSub; set => Set(ref _pickedSub, value); }
    private decimal _pickedSubQty = 1;
    public decimal PickedSubQuantity { get => _pickedSubQty; set => Set(ref _pickedSubQty, value); }
    public ObservableCollection<SubRow> Subs { get; } = new();
    private SubRow? _selectedSub;
    public SubRow? SelectedSub { get => _selectedSub; set => Set(ref _selectedSub, value); }
    public RelayCommand AddSubCommand { get; }

    // Bought hardware from inventory used in one of these.
    public class HardwareRow : ViewModelBase
    {
        public int PartId { get; init; }
        public string Name { get; init; } = "";
        public string Unit { get; init; } = "ea";
        private decimal _quantity = 1;
        public decimal Quantity { get => _quantity; set => Set(ref _quantity, value <= 0 ? 1 : value); }
    }
    public ObservableCollection<Part> InventoryParts { get; } = new();
    private Part? _pickedPart;
    public Part? PickedPart { get => _pickedPart; set => Set(ref _pickedPart, value); }
    private decimal _pickedPartQty = 1;
    public decimal PickedPartQuantity { get => _pickedPartQty; set => Set(ref _pickedPartQty, value); }
    public ObservableCollection<HardwareRow> Hardware { get; } = new();
    private HardwareRow? _selectedHardware;
    public HardwareRow? SelectedHardware { get => _selectedHardware; set => Set(ref _selectedHardware, value); }
    public RelayCommand AddHardwareCommand { get; }
    public RelayCommand RemoveHardwareCommand { get; }
    public RelayCommand RemoveSubCommand { get; }
    private Dictionary<int, List<int>> _childrenOf = new();
    private AssemblyTaskRow? _selectedTask;
    public AssemblyTaskRow? SelectedTask { get => _selectedTask; set => Set(ref _selectedTask, value); }

    public decimal TotalComponentHours => Components.Sum(c => c.TotalMinutes) / 60m;
    public decimal TotalTaskHours => Tasks.Sum(t => t.HoursPerAssembly);
    public string HoursPerDayText => $"Days are worked out from {ShopCalendar.HoursPerDay:0.#} shop hours per day (Settings > General > Shop hours).";

    public RelayCommand AddComponentCommand { get; }
    public RelayCommand RemoveComponentCommand { get; }
    public RelayCommand AddTaskCommand { get; }
    public RelayCommand RemoveTaskCommand { get; }
    public RelayCommand MoveTaskUpCommand { get; }
    public RelayCommand MoveTaskDownCommand { get; }
    public RelayCommand GenerateTasksCommand { get; }

    // Order operations normally happen in on the shop floor.

    public AssemblyEditViewModel(int? id)
    {
        _id = id;
        using var db = new AppDbContext();
        foreach (var c in db.FabricationComponents.OrderBy(c => c.Group).ThenBy(c => c.Name).ToList()) Library.Add(c);
        foreach (var o in db.Assemblies.Where(x => id == null || x.Id != id).OrderBy(x => x.Name).ToList()) OtherAssemblies.Add(o);
        foreach (var p in db.Parts.Where(p => p.Active).OrderBy(p => p.PartNumber).ThenBy(p => p.Name).ToList()) InventoryParts.Add(p);
        _childrenOf = db.AssemblyChildren.ToList().GroupBy(c => c.AssemblyId).ToDictionary(g => g.Key, g => g.Select(c => c.ChildAssemblyId).ToList());

        if (id is int aid)
        {
            var a = db.Assemblies.Include(x => x.Components).ThenInclude(c => c.Component).Include(x => x.Tasks)
                .Include(x => x.SubAssemblies).ThenInclude(s => s.ChildAssembly).Include(x => x.Hardware).ThenInclude(h => h.Part).First(x => x.Id == aid);
            foreach (var h in a.Hardware.OrderBy(h => h.SortOrder).ThenBy(h => h.Id))
                if (h.Part != null) Hardware.Add(new HardwareRow { PartId = h.PartId, Name = h.Part.ToString(), Unit = h.Part.Unit, Quantity = h.Quantity });
            foreach (var sub in a.SubAssemblies.OrderBy(s => s.SortOrder).ThenBy(s => s.Id))
                if (sub.ChildAssembly != null) Subs.Add(new SubRow { AssemblyId = sub.ChildAssemblyId, Name = sub.ChildAssembly.Name, Quantity = sub.Quantity });
            Name = a.Name; Description = a.Description; Notes = a.Notes;
            foreach (var c in a.Components.OrderBy(c => c.SortOrder).ThenBy(c => c.Id))
                if (c.Component != null) AddRow(c.Component, c.Quantity);
            foreach (var t in a.Tasks.OrderBy(t => t.SortOrder).ThenBy(t => t.Id))
                AddTaskRow(t.Name, t.HoursPerAssembly);
        }

        AddComponentCommand = new RelayCommand(() =>
        {
            if (PickedComponent == null) return;
            var qty = PickedQuantity <= 0 ? 1 : PickedQuantity;
            var existing = Components.FirstOrDefault(c => c.Component.Id == PickedComponent.Id);
            if (existing != null) existing.Quantity += qty; else AddRow(PickedComponent, qty);
            PickedQuantity = 1;
            Totals();
        }, () => PickedComponent != null);
        RemoveComponentCommand = new RelayCommand(() => { if (SelectedComponent != null) Components.Remove(SelectedComponent); Totals(); }, () => SelectedComponent != null);
        AddTaskCommand = new RelayCommand(() => { var t = AddTaskRow("New task", 1); SelectedTask = t; Totals(); });
        RemoveTaskCommand = new RelayCommand(() => { if (SelectedTask != null) Tasks.Remove(SelectedTask); Totals(); }, () => SelectedTask != null);
        MoveTaskUpCommand = new RelayCommand(() => Move(-1), () => SelectedTask != null && Tasks.IndexOf(SelectedTask) > 0);
        MoveTaskDownCommand = new RelayCommand(() => Move(1), () => SelectedTask != null && Tasks.IndexOf(SelectedTask) < Tasks.Count - 1);
        GenerateTasksCommand = new RelayCommand(GenerateTasks, () => Components.Count > 0);
        AddSubCommand = new RelayCommand(() =>
        {
            if (PickedSub == null) return;
            if (_id is int me && AssemblyPlanner.WouldLoop(me, PickedSub.Id, i => _childrenOf.TryGetValue(i, out var l) ? l : new List<int>()))
            {
                MessageBox.Show($"\"{PickedSub.Name}\" already contains this assembly, so it can't also go inside it.", "Assembly", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var qty = PickedSubQuantity <= 0 ? 1 : PickedSubQuantity;
            var existing = Subs.FirstOrDefault(s => s.AssemblyId == PickedSub.Id);
            if (existing != null) existing.Quantity += qty; else Subs.Add(new SubRow { AssemblyId = PickedSub.Id, Name = PickedSub.Name, Quantity = qty });
            PickedSubQuantity = 1;
        }, () => PickedSub != null);
        AddHardwareCommand = new RelayCommand(() =>
        {
            if (PickedPart == null) return;
            var qty = PickedPartQuantity <= 0 ? 1 : PickedPartQuantity;
            var existing = Hardware.FirstOrDefault(h => h.PartId == PickedPart.Id);
            if (existing != null) existing.Quantity += qty;
            else Hardware.Add(new HardwareRow { PartId = PickedPart.Id, Name = PickedPart.ToString(), Unit = PickedPart.Unit, Quantity = qty });
            PickedPartQuantity = 1;
        }, () => PickedPart != null);
        RemoveHardwareCommand = new RelayCommand(() => { if (SelectedHardware != null) Hardware.Remove(SelectedHardware); }, () => SelectedHardware != null);
        RemoveSubCommand = new RelayCommand(() => { if (SelectedSub != null) Subs.Remove(SelectedSub); }, () => SelectedSub != null);
    }

    private void AddRow(FabricationComponent c, decimal qty)
        => Components.Add(new AssemblyComponentRow { Component = c, Quantity = qty, Changed = Totals });

    private AssemblyTaskRow AddTaskRow(string name, decimal hours)
    {
        var t = new AssemblyTaskRow { Name = name, HoursPerAssembly = hours, Changed = Totals };
        Tasks.Add(t);
        return t;
    }

    private void Totals()
    {
        OnPropertyChanged(nameof(TotalComponentHours));
        OnPropertyChanged(nameof(TotalTaskHours));
    }

    private void Move(int delta)
    {
        if (SelectedTask == null) return;
        var i = Tasks.IndexOf(SelectedTask);
        var j = i + delta;
        if (j < 0 || j >= Tasks.Count) return;
        var keep = SelectedTask;
        Tasks.Move(i, j);
        SelectedTask = keep;
    }

    /// <summary>One task per operation (Cut, Weld, Paint...), hours = sum of that operation's component minutes.</summary>
    private void GenerateTasks()
    {
        if (Tasks.Count > 0 && MessageBox.Show("Replace the current task list with one task per operation, using the component times?",
                "Generate tasks", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        Tasks.Clear();
        // One task per step (a component's own steps, or its main operation), in shop order.
        var groups = Components.SelectMany(c => c.Component.Breakdown().Select(b => (b.Step, Minutes: b.Minutes * c.Quantity)))
            .GroupBy(x => x.Step)
            .OrderBy(g => AssemblyPlanner.StepRank(g.Key));
        foreach (var g in groups)
        {
            var hours = Math.Round(g.Sum(x => x.Minutes) / 60m, 2, System.MidpointRounding.AwayFromZero);
            AddTaskRow(g.Key, hours <= 0 ? 0.25m : hours);
        }
        Totals();
    }

    public string? Save()
    {
        if (string.IsNullOrWhiteSpace(Name)) return "Assembly name is required.";
        if (Tasks.Any(t => string.IsNullOrWhiteSpace(t.Name))) return "Every task needs a name.";

        using var db = new AppDbContext();
        var e = _id is int id ? db.Assemblies.Include(a => a.Components).Include(a => a.Tasks).Include(a => a.SubAssemblies).Include(a => a.Hardware).First(a => a.Id == id) : new Assembly();
        e.Name = Name.Trim(); e.Description = Description.Trim(); e.Notes = Notes.Trim();
        e.Components.Clear();
        int n = 0;
        foreach (var c in Components) e.Components.Add(new AssemblyComponent { ComponentId = c.Component.Id, Quantity = c.Quantity, SortOrder = n++ });
        e.Tasks.Clear();
        n = 0;
        foreach (var t in Tasks) e.Tasks.Add(new AssemblyTask { Name = t.Name.Trim(), HoursPerAssembly = t.HoursPerAssembly, SortOrder = n++ });
        e.SubAssemblies.Clear();
        n = 0;
        foreach (var sr in Subs) e.SubAssemblies.Add(new AssemblyChild { ChildAssemblyId = sr.AssemblyId, Quantity = sr.Quantity, SortOrder = n++ });
        e.Hardware.Clear();
        n = 0;
        foreach (var h in Hardware) e.Hardware.Add(new AssemblyHardware { PartId = h.PartId, Quantity = h.Quantity, SortOrder = n++ });
        if (_id == null) db.Assemblies.Add(e);
        db.SaveChanges();
        return null;
    }
}
