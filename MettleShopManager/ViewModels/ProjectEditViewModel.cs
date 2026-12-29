using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace MettleShopManager.ViewModels;

public class ProjectEditViewModel : ViewModelBase
{
    private int? _id;
    public bool IsSaved => _id != null;

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    public ObservableCollection<Client> Clients { get; } = new();

    private Client? _selectedClient;
    public Client? SelectedClient { get => _selectedClient; set { Set(ref _selectedClient, value); OnPropertyChanged(nameof(ClientDetails)); } }

    private string _location = "";
    public string Location { get => _location; set => Set(ref _location, value); }

    private DateTime _startDate = DateTime.Today;
    public DateTime StartDate { get => _startDate; set => Set(ref _startDate, value); }

    public string[] StatusOptions { get; } = Project.Statuses;

    private int _number;
    public int Number { get => _number; set => Set(ref _number, value); }

    private DateTime? _endDate;
    public DateTime? EndDate { get => _endDate; set => Set(ref _endDate, value); }

    private decimal _contractValue;
    public decimal ContractValue { get => _contractValue; set { Set(ref _contractValue, value); RecalcSheet(); Billing?.Recalc(); } }
    /// <summary>Contract, change orders and stage billing (the Contract &amp; billing tab).</summary>
    public ProjectBillingViewModel Billing { get; private set; }
    /// <summary>People on this project (1 = the shop's shared worker; extra ones work only this project).</summary>
    public int Workers { get => _workers; set => Set(ref _workers, Math.Clamp(value, 1, 20)); }
    private int _workers = 1;

    public string ClientDetails => SelectedClient == null ? "" :
        string.Join("  ·  ", new[] { SelectedClient.Contact, SelectedClient.Phone, SelectedClient.Email, SelectedClient.Address }.Where(x => !string.IsNullOrWhiteSpace(x)));

    // ---- Estimate sheet ----
    public ObservableCollection<SheetLineItem> SheetLines { get; } = new();
    public string[] SheetCategories { get; } = ProjectSheetLine.Categories;
    private decimal _sheetContingency = 5m;
    public decimal SheetContingency { get => _sheetContingency; set { Set(ref _sheetContingency, value); RecalcSheet(); } }
    private decimal _sheetMarkup = 20m;
    public decimal SheetMarkup { get => _sheetMarkup; set { Set(ref _sheetMarkup, value); RecalcSheet(); } }
    public decimal SheetDirect => SheetLines.Sum(l => l.Amount);
    public decimal SheetContAmount => SheetDirect * SheetContingency / 100m;
    public decimal SheetCost => SheetDirect + SheetContAmount;
    public decimal SheetMarkupAmount => SheetCost * SheetMarkup / 100m;
    public decimal SheetPrice => SheetCost + SheetMarkupAmount;
    public decimal PriceForForecast => (SheetPrice > 0 ? SheetPrice : ContractValue) + ApprovedChanges;
    private decimal ApprovedChanges => Finance?.ApprovedChanges.Sum(c => c.Price) ?? 0;
    public string SheetPriceLabel => (SheetPrice > 0 ? "Estimated price to customer" : "Contract value") + (ApprovedChanges != 0 ? " + change orders" : "");
    public RelayCommand AddSheetLineCommand { get; }
    public RelayCommand RemoveSheetLineCommand { get; }

    // Estimate vs actual (needs the money figures)
    public ObservableCollection<SheetCompareRow> Compare { get; } = new();
    private ProjectFinance? _finance;
    public ProjectFinance? Finance { get => _finance; private set => Set(ref _finance, value); }
    public decimal ForecastCost => ProjectFinance.ForecastCost(Compare);
    public decimal ForecastProfit => Math.Max(PriceForForecast, Finance?.Billed ?? 0) - ForecastCost;
    public decimal CompareEstimated => Compare.Sum(c => c.Estimated);
    public decimal CompareCommitted => Compare.Sum(c => c.Committed);
    public decimal CompareActual => Compare.Sum(c => c.Actual);
    public decimal CompareRemaining => Compare.Sum(c => c.Remaining);

    public void RefreshFinance()
    {
        Billing.Refresh(_id);
        if (_id is not int pid) { Finance = null; Compare.Clear(); RecalcSheet(); return; }
        try { Finance = ProjectFinance.Build(pid); } catch { Finance = null; }
        RecalcSheet();
    }

    private void RecalcSheet()
    {
        if (Compare == null) return;
        Compare.Clear();
        if (Finance != null)
            foreach (var r in Finance.Compare(SheetLines.Select(l => l.ToModel(0)))) Compare.Add(r);
        foreach (var n in new[] { nameof(SheetDirect), nameof(SheetContAmount), nameof(SheetCost), nameof(SheetMarkupAmount), nameof(SheetPrice),
                     nameof(PriceForForecast), nameof(SheetPriceLabel), nameof(ForecastCost), nameof(ForecastProfit),
                     nameof(CompareEstimated), nameof(CompareCommitted), nameof(CompareActual), nameof(CompareRemaining) })
            OnPropertyChanged(n);
    }

    private string _status = "Planning";
    public string Status { get => _status; set => Set(ref _status, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    // ---- Tasks / Gantt ----
    public ObservableCollection<ProjectTaskViewModel> Tasks { get; } = new();

    private ProjectTaskViewModel? _selectedTask;
    public ProjectTaskViewModel? SelectedTask { get => _selectedTask; set => Set(ref _selectedTask, value); }

    public RelayCommand AddTaskCommand { get; }
    public RelayCommand EditTaskCommand { get; }
    public RelayCommand RemoveTaskCommand { get; }

    public event Action? TasksChanged;
    /// <summary>The user changed tasks from a dialog (for the "unsaved changes" check).</summary>
    public event Action? UserEdited;
    /// <summary>Everything in the window was just saved, also when making an invoice or estimate did it.</summary>
    public event Action? Saved;

    /// <summary>Adds tasks copied in from a template (old "Use as template...").</summary>
    public void AppendTasks(System.Collections.Generic.IEnumerable<ProjectTaskViewModel> tasks)
    {
        foreach (var t in tasks) Tasks.Add(t);
        TasksChanged?.Invoke();
    }

    // ---- Assemblies & components ----
    public ObservableCollection<Assembly> LibraryAssemblies { get; } = new();
    private Assembly? _pickedAssembly;
    public Assembly? PickedAssembly { get => _pickedAssembly; set => Set(ref _pickedAssembly, value); }
    private decimal _pickedAssemblyQty = 1;
    public decimal PickedAssemblyQty { get => _pickedAssemblyQty; set => Set(ref _pickedAssemblyQty, value); }

    public ObservableCollection<ProjectAssemblyItem> Assemblies { get; } = new();
    private ProjectAssemblyItem? _selectedAssembly;
    public ProjectAssemblyItem? SelectedAssembly { get => _selectedAssembly; set => Set(ref _selectedAssembly, value); }
    public ObservableCollection<ProjectComponentItem> ProjectComponents { get; } = new();
    /// <summary>Bought hardware the project's assemblies and systems need (reserved from stock on save).</summary>
    public ObservableCollection<ProjectHardwareItem> ProjectHardware { get; } = new();
    public bool HasHardware => ProjectHardware.Count > 0;
    /// <summary>Marks the stock reservations this window makes for hardware, so a save can replace them.</summary>
    public const string HardwareReservationNote = "Hardware for this project's assemblies";
    public decimal TotalComponentHours => ProjectComponents.Sum(c => c.TotalHours);
    public bool HasAssemblyLibrary => LibraryAssemblies.Count > 0;

    // Parts added to the project on their own (not inside an assembly): each step becomes a task.
    public ObservableCollection<FabricationComponent> LibraryComponents { get; } = new();
    private FabricationComponent? _pickedComponent;
    public FabricationComponent? PickedComponent { get => _pickedComponent; set => Set(ref _pickedComponent, value); }
    private decimal _pickedComponentQty = 1;
    public decimal PickedComponentQty { get => _pickedComponentQty; set => Set(ref _pickedComponentQty, value); }
    private ProjectComponentItem? _selectedComponent;
    public ProjectComponentItem? SelectedComponent { get => _selectedComponent; set => Set(ref _selectedComponent, value); }
    public RelayCommand AddComponentCommand { get; }
    // System types: pick one and everything it's built from fills in.
    public ObservableCollection<SystemType> LibrarySystems { get; } = new();
    private SystemType? _pickedSystem;
    public SystemType? PickedSystem { get => _pickedSystem; set => Set(ref _pickedSystem, value); }
    private decimal _pickedSystemQty = 1;
    public decimal PickedSystemQty { get => _pickedSystemQty; set => Set(ref _pickedSystemQty, value); }
    public RelayCommand AddSystemCommand { get; }
    public RelayCommand RemoveComponentCommand { get; }

    public RelayCommand AddAssemblyCommand { get; }
    public RelayCommand RemoveAssemblyCommand { get; }

    // ---- Attachments ----
    public ObservableCollection<AttachmentViewModel> Attachments { get; } = new();
    public RelayCommand AddAttachmentCommand { get; }
    public RelayCommand RemoveAttachmentCommand { get; }
    public RelayCommand OpenAttachmentCommand { get; }

    private AttachmentViewModel? _selectedAttachment;
    public AttachmentViewModel? SelectedAttachment
    {
        get => _selectedAttachment;
        set => Set(ref _selectedAttachment, value);
    }

    public ProjectEditViewModel(int? id)
    {
        _id = id;
        RememberVersion<Project>(_id);
        Tasks.CollectionChanged += (_, e) =>
        {
            if (e.NewItems != null) foreach (ProjectTaskViewModel t in e.NewItems) t.PhaseMoveRequested += OnPhaseMove;
            if (e.OldItems != null) foreach (ProjectTaskViewModel t in e.OldItems) t.PhaseMoveRequested -= OnPhaseMove;
        };

        using var db = new AppDbContext();
        foreach (var c in db.Clients.OrderBy(c => c.Company))
            Clients.Add(c);

        foreach (var a in db.Assemblies.Include(a => a.Components).ThenInclude(c => c.Component!).ThenInclude(c => c.Operations).Include(a => a.Tasks)
                     .Include(a => a.SubAssemblies).Include(a => a.Hardware).ThenInclude(h => h.Part).AsSplitQuery()
                     .OrderBy(a => a.Name).ToList())
            LibraryAssemblies.Add(a);
        foreach (var c in db.FabricationComponents.Include(c => c.Operations).OrderBy(c => c.Group).ThenBy(c => c.Name).ToList())
            LibraryComponents.Add(c);
        foreach (var st in db.SystemTypes.Include(x => x.Assemblies).OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToList())
            LibrarySystems.Add(st);

        if (id is int projectId)
        {
            var p = db.Projects
                .Include(p => p.Tasks)
                .Include(p => p.Attachments)
                .Include(p => p.Assemblies)
                .Include(p => p.Components)
                .Include(p => p.Hardware)
                .Include(p => p.SheetLines)
                .First(p => p.Id == projectId);

            Number = p.Number;
            _endDate = p.EndDate;
            _contractValue = p.ContractValue;
            _workers = Math.Max(1, p.Workers);
            _sheetContingency = p.SheetContingency;
            _sheetMarkup = p.SheetMarkup;
            foreach (var l in p.SheetLines.OrderBy(l => l.SortOrder).ThenBy(l => l.Id))
                AddSheetItem(new SheetLineItem { Category = l.Category, Description = l.Description, Qty = l.Qty, Unit = l.Unit, UnitCost = l.UnitCost });

            var paById = new Dictionary<int, ProjectAssemblyItem>();
            foreach (var pa in p.Assemblies.OrderBy(a => a.AddedAt))
            {
                var item = new ProjectAssemblyItem { AssemblyId = pa.AssemblyId, Name = pa.Name, Quantity = pa.Quantity, AddedAt = pa.AddedAt };
                Assemblies.Add(item);
                paById[pa.Id] = item;
            }
            var pcById = new Dictionary<int, ProjectComponentItem>();
            foreach (var c in p.Components.OrderBy(c => c.Id))
            {
                var ci = new ProjectComponentItem
                {
                    FromAssembly = c.ProjectAssemblyId is int cpa && paById.TryGetValue(cpa, out var fa) ? fa : null,
                    ComponentId = c.ComponentId, Name = c.Name, Group = c.Group, Style = c.Style,
                    MinutesPerUnit = c.MinutesPerUnit, Quantity = c.Quantity
                };
                ProjectComponents.Add(ci);
                pcById[c.Id] = ci;
            }
            foreach (var h in p.Hardware.OrderBy(h => h.Id))
                ProjectHardware.Add(new ProjectHardwareItem
                {
                    FromAssembly = h.ProjectAssemblyId is int hpa && paById.TryGetValue(hpa, out var hfa) ? hfa : null,
                    PartId = h.PartId, Name = h.Name, Unit = h.Unit, Quantity = h.Quantity,
                });

            Name = p.Name;
            Location = p.Location;
            StartDate = p.StartDate;
            Status = p.Status;
            Notes = p.Notes;
            if (p.ClientId is int cid) _selectedClient = Clients.FirstOrDefault(c => c.Id == cid);

            var vmById = new Dictionary<int, ProjectTaskViewModel>();
            foreach (var t in p.Tasks)
            {
                var vm = new ProjectTaskViewModel
                {
                    Id = t.Id, Name = t.Name, StartDate = t.StartDate, DurationDays = t.DurationDays, DurationHours = t.DurationHours, SortOrder = t.SortOrder,
                    IsPhase = t.IsPhase, IsMilestone = t.IsMilestone, PercentComplete = t.PercentComplete, Owner = t.Owner,
                    Status = string.IsNullOrWhiteSpace(t.Status) ? "Not started" : t.Status, Notes = t.Notes, EstimatedHours = t.EstimatedHours,
                    BaselineStart = t.BaselineStart, BaselineEnd = t.BaselineEnd, CriticalOverride = t.CriticalOverride, Color = t.Color,
                    LockedDate = t.LockedDate, ActualFinish = t.ActualFinish,
                };
                if (t.ProjectAssemblyId is int tpa && paById.TryGetValue(tpa, out var tfa)) vm.FromAssembly = tfa;
                if (t.ProjectComponentId is int tpc && pcById.TryGetValue(tpc, out var tfc)) vm.FromComponent = tfc;
                vm.SourceComponentId = t.SourceComponentId; vm.SourceStep = t.SourceStep ?? ""; vm.SourcePieces = t.SourcePieces;
                if (!string.IsNullOrEmpty(t.Parts)) vm.SetParts(t.Parts);
                Tasks.Add(vm);
                vmById[t.Id] = vm;
            }
            foreach (var t in p.Tasks)
            {
                vmById[t.Id].SetDeps(t.Dependencies().Where(d => vmById.ContainsKey(d.TaskId)).Select(d => new DepLink(vmById[d.TaskId], d.Type, d.LagDays)));
                if (t.ParentTaskId is int parId && vmById.TryGetValue(parId, out var parVm) && parVm.IsPhase)
                    vmById[t.Id].Phase = parVm;
            }

            RefreshPartTaskHours();
            ScheduleMath.FitPhases(Tasks);   // phases show the span of their tasks from the start

            foreach (var a in p.Attachments.OrderBy(a => a.AddedAt))
                Attachments.Add(new AttachmentViewModel { Id = a.Id, FileName = a.FileName, Category = a.Category, RelativePath = a.RelativePath, AddedAt = a.AddedAt });
        }

        if (id == null)
            Number = DocNumbers.Next(db.UsedNumbers("Project"));

        Billing = new ProjectBillingViewModel(_id, () => ContractValue);
        RefreshAssemblyStats();
        AddSheetLineCommand = new RelayCommand(() => AddSheetItem(new SheetLineItem()));
        RemoveSheetLineCommand = new RelayCommand(o => { if (o is SheetLineItem l) { SheetLines.Remove(l); RecalcSheet(); } });
        CreateInvoiceCommand = new RelayCommand(CreateInvoice, () => IsSaved && PageAccess.CanCreateInvoices);
        CreateEstimateCommand = new RelayCommand(CreateEstimate, () => IsSaved && PageAccess.CanCreateEstimates);
        SetBaselineCommand = new RelayCommand(SetBaseline, () => Tasks.Count > 0);
        RefreshFinance();
        AddAssemblyCommand = new RelayCommand(AddAssembly, () => PickedAssembly != null);
        AddComponentCommand = new RelayCommand(AddComponent, () => PickedComponent != null);
        AddSystemCommand = new RelayCommand(AddSystem, () => PickedSystem != null);
        RemoveComponentCommand = new RelayCommand(RemoveComponent, () => SelectedComponent?.IsDirect == true);
        RemoveAssemblyCommand = new RelayCommand(RemoveAssembly, () => SelectedAssembly != null);

        AddTaskCommand = new RelayCommand(AddTask);
        EditTaskCommand = new RelayCommand(EditTask, () => SelectedTask != null);
        RemoveTaskCommand = new RelayCommand(RemoveTask, () => SelectedTask != null);

        AddAttachmentCommand = new RelayCommand(AddAttachment, () => IsSaved);
        RemoveAttachmentCommand = new RelayCommand(RemoveAttachment, () => SelectedAttachment != null);
        OpenAttachmentCommand = new RelayCommand(OpenAttachment, () => SelectedAttachment != null);
    }

    /// <summary>Adds an assembly: its components (x quantity) go on the project, and its tasks are
    /// added to the schedule in order, each after the previous one.</summary>
    private void AddAssembly()
    {
        var a = PickedAssembly;
        if (a == null) return;
        var qty = PickedAssemblyQty <= 0 ? 1 : PickedAssemblyQty;

        var item = new ProjectAssemblyItem { AssemblyId = a.Id, Name = a.Name, Quantity = qty, AddedAt = DateTime.Now };
        Assemblies.Add(item);
        _buildPhase = NewPhase(item.ToString(), item);
        AddBuild(AssemblyPlanner.Expand(a, qty, FindAssembly), item);
        _buildPhase = null;
        AfterListEdit();

        PickedAssemblyQty = 1;
        RefreshAssemblyStats();
        TasksChanged?.Invoke();
    }

    private Assembly? FindAssembly(int id) => LibraryAssemblies.FirstOrDefault(x => x.Id == id);

    /// <summary>While an assembly or system is being added, its tasks go under one phase named after it
    /// (so the Gantt shows them as a group; removing the assembly removes the phase too).</summary>
    private ProjectTaskViewModel? _buildPhase;

    private ProjectTaskViewModel NewPhase(string name, ProjectAssemblyItem item)
    {
        var start = ShopCalendar.NextWorkMoment(StartDate.Date + ShopCalendar.OpenOn(StartDate));
        var ph = new ProjectTaskViewModel { Name = name, IsPhase = true, StartDate = start.Date, DurationDays = 1, FromAssembly = item };
        Tasks.Add(ph);
        return ph;
    }

    /// <summary>Puts a worked-out assembly on the project: assemblies inside it first (each with its own
    /// parts and work), its own parts (one task per step), then its own work once all of that is done.
    /// Returns the tasks that finish it.</summary>
    private List<ProjectTaskViewModel> AddBuild(AssemblyPlanner.BuildNode node, ProjectAssemblyItem item)
    {
        var ends = new List<ProjectTaskViewModel>();
        foreach (var inside in node.Inside) ends.AddRange(AddBuild(inside, item));
        foreach (var (part, qty) in node.Hardware)
        {
            var have = ProjectHardware.FirstOrDefault(h => h.FromAssembly == item && h.PartId == part.Id);
            if (have != null) have.Quantity += qty;
            else ProjectHardware.Add(new ProjectHardwareItem { FromAssembly = item, PartId = part.Id, Name = part.ToString(), Unit = part.Unit, Quantity = qty });
        }
        foreach (var (part, pieces) in node.Parts)
        {
            var ci = new ProjectComponentItem
            {
                FromAssembly = item, ComponentId = part.Id, Name = part.Name, Group = part.Group,
                Style = part.Style, MinutesPerUnit = part.MinutesPerUnit, Quantity = pieces,
            };
            ProjectComponents.Add(ci);
            if (AddPartTasks(part, pieces, ci, item, null) is ProjectTaskViewModel last) ends.Add(last);
        }
        if (node.Work.Count == 0) return ends;
        ProjectTaskViewModel? prev = null;
        foreach (var (name, hours) in node.Work)
        {
            var task = NewHourTask($"{node.Label}: {name}", hours, item, null);
            if (prev != null) task.DependsOn = prev;
            else task.SetDeps(ends.Select(e => new DepLink(e, "FS", 0)));
            Tasks.Add(task);
            prev = task;
        }
        return new List<ProjectTaskViewModel> { prev! };
    }

    /// <summary>A system type: everything it's built from goes on the project (assemblies, the assemblies
    /// inside them, their parts and step tasks), as one entry that can be removed in one go.</summary>
    private void AddSystem()
    {
        var st = PickedSystem;
        if (st == null) return;
        var qty = PickedSystemQty <= 0 ? 1 : PickedSystemQty;
        if (st.Assemblies.Count == 0)
        {
            MessageBox.Show($"\"{st.Name}\" doesn't list any assemblies yet. Set them under Manufacturing > System Types > What's in it.",
                "Add system", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var item = new ProjectAssemblyItem { AssemblyId = null, Name = "System: " + st.Name, Quantity = qty, AddedAt = DateTime.Now };
        Assemblies.Add(item);
        _buildPhase = NewPhase(qty == 1 ? st.Name : $"{st.Name} x{qty:0.##}", item);
        foreach (var sa in st.Assemblies.OrderBy(x => x.SortOrder).ThenBy(x => x.Id))
            if (FindAssembly(sa.AssemblyId) is Assembly a)
                AddBuild(AssemblyPlanner.Expand(a, qty * sa.Quantity, FindAssembly), item);
        _buildPhase = null;
        PickedSystemQty = 1;
        RefreshAssemblyStats();
        AfterListEdit();
        TasksChanged?.Invoke();
    }

    /// <summary>A part added on its own: its steps become tasks, in order.</summary>
    private void AddComponent()
    {
        var c = PickedComponent;
        if (c == null) return;
        var qty = PickedComponentQty <= 0 ? 1 : PickedComponentQty;
        var ci = new ProjectComponentItem
        {
            ComponentId = c.Id, Name = c.Name, Group = c.Group, Style = c.Style,
            MinutesPerUnit = c.MinutesPerUnit, Quantity = qty,
        };
        ProjectComponents.Add(ci);
        AddPartTasks(c, qty, ci, null, null);
        PickedComponentQty = 1;
        RefreshAssemblyStats();
        AfterListEdit();
        TasksChanged?.Invoke();
    }

    private void RemoveComponent()
    {
        var ci = SelectedComponent;
        if (ci == null || !ci.IsDirect) return;
        if (MessageBox.Show($"Remove \"{ci.Name}\" and the tasks made for it?", "Remove part",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var removing = Tasks.Where(t => t.FromComponent == ci).ToList();
        foreach (var t in Tasks)
            foreach (var p in t.Predecessors.Where(removing.Contains).ToList()) t.RemovePredecessor(p);
        foreach (var t in removing) Tasks.Remove(t);
        ProjectComponents.Remove(ci);
        RefreshAssemblyStats();
        AfterListEdit();
        TasksChanged?.Invoke();
    }

    /// <summary>Adds one task per step of a part ("Cut H-1 Hollow ell", "Drill ..."), each after the one before.
    /// Returns the last one.</summary>
    private ProjectTaskViewModel? AddPartTasks(FabricationComponent lib, decimal pieces, ProjectComponentItem ci, ProjectAssemblyItem? fromAssembly, ProjectTaskViewModel? after)
    {
        var prev = after;
        foreach (var (name, step, hours) in AssemblyPlanner.PartTasks(lib, pieces))
        {
            var task = NewHourTask(name, hours, fromAssembly, ci);
            task.SourceComponentId = lib.Id; task.SourceStep = step; task.SourcePieces = pieces;
            if (prev != null) task.DependsOn = prev;
            Tasks.Add(task);
            prev = task;
        }
        return prev;
    }

    private ProjectTaskViewModel NewHourTask(string name, decimal hours, ProjectAssemblyItem? fromAssembly, ProjectComponentItem? fromComponent)
    {
        var start = ShopCalendar.NextWorkMoment(StartDate.Date + ShopCalendar.OpenOn(StartDate));
        return new ProjectTaskViewModel
        {
            Name = name, StartDate = start, DurationHours = hours, EstimatedHours = hours,
            DurationDays = ProjectTask.DaysFor(start, hours), FromAssembly = fromAssembly, FromComponent = fromComponent,
            Phase = fromAssembly != null ? _buildPhase : null,
        };
    }

    /// <summary>Tasks made from a part's steps follow the part's current step times (until they're finished):
    /// change a step's minutes under Manufacturing > Components and the task hours here change with it.</summary>
    private void RefreshPartTaskHours()
    {
        foreach (var t in Tasks.Where(t => t.SourceComponentId != null && t.SourcePieces > 0 && t.PercentComplete < 100 && t.Status != "Done" && !t.IsSplit))
        {
            var lib = LibraryComponents.FirstOrDefault(c => c.Id == t.SourceComponentId);
            if (lib == null) continue;
            if (AssemblyPlanner.CurrentStepHours(lib, t.SourceStep, t.SourcePieces) is not decimal h || h == t.EstimatedHours) continue;
            t.EstimatedHours = h;
            if (t.IsHourly) { t.DurationHours = h; t.DurationDays = ProjectTask.DaysFor(t.StartDate, h); }
        }
    }

    private void RemoveAssembly()
    {
        var item = SelectedAssembly;
        if (item == null) return;
        if (MessageBox.Show($"Remove \"{item}\" and the components and tasks it added?", "Remove assembly",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        var removing = Tasks.Where(t => t.FromAssembly == item).ToList();
        foreach (var t in Tasks)
            foreach (var p in t.Predecessors.Where(removing.Contains).ToList()) t.RemovePredecessor(p);
        foreach (var t in removing) Tasks.Remove(t);
        foreach (var c in ProjectComponents.Where(c => c.FromAssembly == item).ToList()) ProjectComponents.Remove(c);
        foreach (var h in ProjectHardware.Where(h => h.FromAssembly == item).ToList()) ProjectHardware.Remove(h);
        Assemblies.Remove(item);
        RefreshAssemblyStats();
        TasksChanged?.Invoke();
    }

    /// <summary>The project's hardware is held for it in stock: one open reservation per part (replacing the
    /// ones made by the last save). Reservations someone released or made by hand are left alone. Anything
    /// that leaves stock short shows up in the reorder suggestions.</summary>
    private void SyncHardwareReservations(AppDbContext db, int projectId)
    {
        var old = db.PartReservations.Where(r => r.ProjectId == projectId && r.Status == "Open" && r.Notes == HardwareReservationNote).ToList();
        db.PartReservations.RemoveRange(old);
        var parts = db.Parts.Select(p => p.Id).ToHashSet();
        foreach (var g in ProjectHardware.Where(h => h.PartId is int pid && parts.Contains(pid)).GroupBy(h => h.PartId!.Value))
        {
            var qty = g.Sum(h => h.Quantity);
            if (qty <= 0) continue;
            db.PartReservations.Add(new PartReservation { PartId = g.Key, ProjectId = projectId, Qty = qty, Date = DateTime.Today, Status = "Open", Notes = HardwareReservationNote });
        }
        db.SaveChanges();
    }

    private void RefreshAssemblyStats()
    {
        foreach (var a in Assemblies)
        {
            a.TotalHours = ProjectComponents.Where(c => c.FromAssembly == a).Sum(c => c.TotalHours);
            a.TaskCount = Tasks.Count(t => t.FromAssembly == a);
        }
        // Rebuild so the grid shows the new numbers (plain items don't raise change events).
        var list = Assemblies.ToList();
        Assemblies.Clear();
        foreach (var a in list) Assemblies.Add(a);
        OnPropertyChanged(nameof(TotalComponentHours));
        // Same for hardware: merged quantities need a fresh list to show.
        var hw = ProjectHardware.ToList();
        ProjectHardware.Clear();
        foreach (var h in hw) ProjectHardware.Add(h);
        OnPropertyChanged(nameof(HasHardware));
    }

    /// <summary>Task windows open over the project window that asked for them.</summary>
    private static Window OwnerWindow()
        => Application.Current.Windows.OfType<Views.ProjectEditWindow>().FirstOrDefault(w => w.IsActive)
           ?? Application.Current.Windows.OfType<Views.ProjectEditWindow>().LastOrDefault() as Window
           ?? Application.Current.MainWindow;

    public RelayCommand AddPhaseCommand => _addPhase ??= new RelayCommand(() => AddTask("phase"));
    public RelayCommand AddMilestoneCommand => _addMilestone ??= new RelayCommand(() => AddTask("milestone"));
    private RelayCommand? _addPhase, _addMilestone;

    private void AddTask() => AddTask("task");

    private void AddTask(string kind)
    {
        var task = new ProjectTaskViewModel { DurationDays = 1, StartDate = DateTime.Today, IsPhase = kind == "phase", IsMilestone = kind == "milestone" };
        if (Tasks.Any(t => t.SortOrder > 0)) task.SortOrder = Tasks.Max(t => t.SortOrder) + 1;
        var win = new Views.ProjectTaskEditWindow(task, Tasks) { Owner = OwnerWindow() };
        if (win.ShowDialog() == true)
        {
            Tasks.Add(task);
            CascadeInMemory();
            UserEdited?.Invoke();
            TasksChanged?.Invoke();
        }
    }

    private void EditTask()
    {
        if (SelectedTask == null) return;
        var win = new Views.ProjectTaskEditWindow(SelectedTask, Tasks) { Owner = OwnerWindow() };
        if (win.ShowDialog() == true)
        {
            FixTaskLinks();
            CascadeInMemory();
            FitPhases();
            UserEdited?.Invoke();
            TasksChanged?.Invoke();
        }
    }

    /// <summary>Nothing may depend on a phase, and only phases can hold tasks.</summary>
    private void FixTaskLinks()
    {
        foreach (var t in Tasks)
        {
            foreach (var p in t.Predecessors.Where(p => p.IsPhase || !Tasks.Contains(p) || t.IsPhase).ToList()) t.RemovePredecessor(p);
            if (t.Phase != null && (!t.Phase.IsPhase || t.IsPhase || !Tasks.Contains(t.Phase))) t.Phase = null;
        }
        // Break any "waits on" loop (e.g. from imported data): it can't be scheduled, and the
        // database can't delete/replace rows that point at each other in a circle.
        foreach (var t in Tasks)
            foreach (var p in t.Predecessors.ToList())
                if (WaitsOn(p, t)) t.RemovePredecessor(p);   // p (directly or through others) waits on t: cut the loop here
    }

    /// <summary>True when <paramref name="task"/> waits (directly or through others) on <paramref name="target"/>.</summary>
    public static bool WaitsOn(ProjectTaskViewModel task, ProjectTaskViewModel target)
    {
        var seen = new HashSet<ProjectTaskViewModel>();
        var stack = new Stack<ProjectTaskViewModel>(new[] { task });
        while (stack.Count > 0)
        {
            var cur = stack.Pop();
            if (cur == target) return true;
            if (!seen.Add(cur)) continue;
            foreach (var p in cur.Predecessors) stack.Push(p);
        }
        return false;
    }

    /// <summary>After dragging on the Gantt: reschedule dependent tasks right away (same rules as Save), refit phases, redraw.</summary>
    public RelayCommand LineUpTasksCommand => _lineUp ??= new RelayCommand(() =>
    {
        if (Tasks.Count == 0) return;
        var w = new Views.LineUpTasksWindow { Owner = OwnerWindow() };
        if (w.ShowDialog() != true) return;
        ScheduleMath.LineUp(Tasks, w.Start, w.UseEstimatedHours);
        AfterListEdit();
    });
    private RelayCommand? _lineUp;

    /// <summary>A phase's start date or time was changed: its tasks move with it.</summary>
    private void OnPhaseMove(ProjectTaskViewModel phase, DateTime newStart)
    {
        ScheduleMath.MovePhase(Tasks, phase, newStart);
        AfterListEdit();
    }

    /// <summary>A cell in the task list was changed: same rules as a drag, and the window counts as edited.</summary>
    public void AfterListEdit()
    {
        AfterGanttEdit();
        UserEdited?.Invoke();
    }

    public void AfterGanttEdit()
    {
        CascadeInMemory();
        FitPhases();
        TasksChanged?.Invoke();
    }

    /// <summary>Dependent tasks start where their links put them (the same rules the save uses).</summary>
    public void CascadeInMemory() => ScheduleMath.Cascade(Tasks);

    /// <summary>Phases stretch over the tasks in them.</summary>
    private void FitPhases() => ScheduleMath.FitPhases(Tasks);

    private void SetBaseline()
    {
        if (MessageBox.Show("Save today's schedule as the baseline? Later changes will show against it on the Gantt chart.", "Set baseline",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        foreach (var t in Tasks) { t.BaselineStart = t.StartDate; t.BaselineEnd = t.EndDate; }
        TasksChanged?.Invoke();
    }

    public RelayCommand SetBaselineCommand { get; }
    public RelayCommand CreateInvoiceCommand { get; }
    public RelayCommand CreateEstimateCommand { get; }

    private void AddSheetItem(SheetLineItem item)
    {
        item.Changed += RecalcSheet;
        SheetLines.Add(item);
        RecalcSheet();
    }

    private Document NewDoc(AppDbContext db, DocType type)
    {
        var p = db.Projects.Include(x => x.Client).First(x => x.Id == _id!.Value);
        var c = p.Client;
        return new Document
        {
            Type = type,
            Number = DocNumbers.Next(db.UsedNumbers(type)),
            Date = DateTime.Today,
            ClientId = c?.Id, CustomerName = c?.Name ?? "", CustomerCompany = c?.Company ?? "", CustomerContact = c?.Contact ?? "",
            CustomerAddress = c?.Address ?? "", CustomerPhone = c?.Phone ?? "", CustomerEmail = c?.Email ?? "",
            Job = string.IsNullOrWhiteSpace(p.Location) ? p.Name : p.Location, ProjectId = p.Id,
        };
    }

    private static string DocCategory(string sheetCat) => sheetCat switch
    {
        "Labor" => "Labor / Service",
        "Materials" => "Material",
        _ => "Expense",
    };

    /// <summary>Invoice for the amounts typed on the Contract &amp; billing tab.</summary>
    public void CreateBill()
    {
        const string title = "Create invoice";
        void Say(string text) => MessageBox.Show(text, title, MessageBoxButton.OK, MessageBoxImage.Information);
        if (Billing.Warning != "") { Say(Billing.Warning); return; }
        if (Billing.BillWork == 0 && Billing.Amounts().Count == 0 && !Billing.Release)
        {
            Say("Type how much to bill first: in \"Bill up to %\" or \"Bill now\", or use \"Bill everything left\".");
            return;
        }
        var over = Billing.Rows.Where(r => r.Over).Select(r => $"  - {r.Label}: {Math.Abs(r.LeftAfter):C} more than its value").ToList();
        if (over.Count > 0 && MessageBox.Show("This bills more than the contract has for:\n\n" + string.Join("\n", over) + "\n\nCreate the invoice anyway?", title,
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        if (!Save()) return;
        using var db = new AppDbContext();
        var inv = NewDoc(db, DocType.Invoice);
        ProjectBilling.CopyTax(db, inv);
        ProjectBilling.Build(db, _id!.Value).Fill(inv, Billing.Amounts(), Billing.RetainagePct, Billing.Release);
        db.Documents.Add(inv);
        db.SaveChanges();
        Billing.ClearBill();
        new Views.DocumentEditWindow(DocType.Invoice, inv.Id) { Owner = Application.Current.MainWindow }.ShowRecord();
        RefreshFinance();
    }

    /// <summary>Old app's projectToInvoice: first invoice bills the priced sheet lines (with contingency and markup);
    /// after that it bills whatever is left of the contract value. With stages, change orders or retainage, it bills what's left of each.</summary>
    private void CreateInvoice()
    {
        if (!Save()) return;
        using var db = new AppDbContext();
        var contract = ProjectBilling.Build(db, _id!.Value);
        var sheetFirst = contract.Billed == 0 && SheetLines.Any(l => !string.IsNullOrWhiteSpace(l.Description) && l.UnitCost > 0);
        if (contract.HasStages || contract.Held != 0 || Billing.RetainagePct > 0 || (contract.Changes != 0 && !sheetFirst))
        {
            Billing.BillEverything();
            if (Billing.Amounts().Count == 0 && !Billing.Release) { MessageBox.Show("The whole contract is billed already.", "Create invoice", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            CreateBill();
            return;
        }
        var inv = NewDoc(db, DocType.Invoice);
        var billed = contract.Billed;
        var factor = (1 + SheetContingency / 100m) * (1 + SheetMarkup / 100m);
        var priced = SheetLines.Where(l => !string.IsNullOrWhiteSpace(l.Description) && l.UnitCost > 0).ToList();
        if (billed == 0 && priced.Count > 0)
            foreach (var l in priced)
                inv.Items.Add(new DocItem { Category = DocCategory(l.Category), Description = l.Description, Qty = l.Qty, Rate = Math.Round(l.UnitCost * factor, 2, System.MidpointRounding.AwayFromZero) });
        else if (ContractValue - billed > 0.005m)
            inv.Items.Add(new DocItem { Category = "Labor / Service", Description = billed > 0 ? $"Balance of contract: {Name}" : $"Contract: {Name}", Qty = 1, Rate = ContractValue - billed });
        if (contract.Changes != 0)   // the sheet's lines, then each approved change order on its own line
            contract.Fill(inv, contract.EverythingLeft().Where(x => x.Key[0] == 'C').ToDictionary(x => x.Key, x => x.Value), 0, false);
        db.Documents.Add(inv);
        db.SaveChanges();
        new Views.DocumentEditWindow(DocType.Invoice, inv.Id) { Owner = Application.Current.MainWindow }.ShowRecord();
        RefreshFinance();
    }

    /// <summary>Customer estimate from the sheet: each line priced with contingency and markup built in.</summary>
    private void CreateEstimate()
    {
        if (!Save()) return;
        using var db = new AppDbContext();
        var est = NewDoc(db, DocType.Estimate);
        var factor = (1 + SheetContingency / 100m) * (1 + SheetMarkup / 100m);
        foreach (var l in SheetLines.Where(l => !string.IsNullOrWhiteSpace(l.Description)))
            est.Items.Add(new DocItem { Category = DocCategory(l.Category), Description = l.Description, Qty = l.Qty, Rate = Math.Round(l.UnitCost * factor, 2, System.MidpointRounding.AwayFromZero) });
        if (est.Items.Count == 0)
        {
            MessageBox.Show("Add some lines with a description to the estimate sheet first.", "Create estimate", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        db.Documents.Add(est);
        db.SaveChanges();
        new Views.DocumentEditWindow(DocType.Estimate, est.Id) { Owner = Application.Current.MainWindow }.ShowRecord();
    }

    private void RemoveTask()
    {
        if (SelectedTask == null) return;
        // Clear anything that depended on this task so we don't leave a dangling reference.
        foreach (var t in Tasks)
            if (t.Predecessors.Contains(SelectedTask)) t.RemovePredecessor(SelectedTask);
        foreach (var t in Tasks.Where(t => t.Phase == SelectedTask))
            t.Phase = null;
        Tasks.Remove(SelectedTask);
        UserEdited?.Invoke();
        TasksChanged?.Invoke();
    }

    public bool Save()
    {
        using var db = new AppDbContext();
        Project entity = _id is int id
            ? db.Projects.Include(p => p.Tasks).Include(p => p.Assemblies).Include(p => p.Components).Include(p => p.Hardware).Include(p => p.SheetLines).Include(p => p.BillingLines).First(p => p.Id == id)
            : new Project();
        if (!VersionOk(db, entity, "project")) return false;
        if (_id == null) Number = NumberGuard.Free(Number, db.UsedNumbers("Project"), "Project");

        entity.Name = Name.Trim();
        entity.ClientId = SelectedClient?.Id;
        entity.Location = Location.Trim();
        // Old app: moving an existing project's start date moves its whole schedule by the same amount.
        if (_id != null && entity.StartDate.Date != StartDate.Date && Tasks.Count > 0)
        {
            var shift = (StartDate.Date - entity.StartDate.Date).Days;
            foreach (var t in Tasks) t.StartDate = t.StartDate.AddDays(shift);
        }
        entity.StartDate = StartDate;
        entity.Status = Status;
        entity.Notes = Notes.Trim();
        entity.Number = Number;
        entity.EndDate = EndDate;
        entity.ContractValue = ContractValue;
        var stagesSaved = Billing.SaveTo(entity);
        entity.Workers = Math.Max(1, Workers);
        entity.SheetContingency = SheetContingency;
        entity.SheetMarkup = SheetMarkup;
        db.ProjectSheetLines.RemoveRange(entity.SheetLines);
        entity.SheetLines.Clear();
        int order = 0;
        foreach (var l in SheetLines) entity.SheetLines.Add(l.ToModel(order++));

        FixTaskLinks();
        FitPhases();

        // Replace tasks, assemblies and components wholesale, same pattern used for document line items.
        // The old rows' "waits on" links are cleared first: rows that point at each other can't be
        // deleted in one go (SQLite checks each delete; a loop has no safe order).
        if (entity.Tasks.Any(t => t.DependsOnTaskId != null))
        {
            foreach (var t in entity.Tasks) t.DependsOnTaskId = null;
            db.SaveChanges(); VersionSaved(entity);
        }
        entity.Tasks.Clear();
        entity.Components.Clear();
        entity.Hardware.Clear();
        entity.Assemblies.Clear();
        var paToEntity = new Dictionary<ProjectAssemblyItem, ProjectAssembly>();
        foreach (var a in Assemblies)
        {
            var pa = new ProjectAssembly { AssemblyId = a.AssemblyId, Name = a.Name, Quantity = a.Quantity, AddedAt = a.AddedAt };
            entity.Assemblies.Add(pa);
            paToEntity[a] = pa;
        }
        var pcToEntity = new Dictionary<ProjectComponentItem, ProjectComponent>();
        foreach (var c in ProjectComponents)
        {
            var pc = new ProjectComponent
            {
                ProjectAssembly = c.FromAssembly != null && paToEntity.TryGetValue(c.FromAssembly, out var cpa) ? cpa : null,
                ComponentId = c.ComponentId, Name = c.Name, Group = c.Group, Style = c.Style,
                MinutesPerUnit = c.MinutesPerUnit, Quantity = c.Quantity
            };
            entity.Components.Add(pc);
            pcToEntity[c] = pc;
        }
        foreach (var h in ProjectHardware)
            entity.Hardware.Add(new ProjectHardware
            {
                ProjectAssembly = h.FromAssembly != null && paToEntity.TryGetValue(h.FromAssembly, out var hpa) ? hpa : null,
                PartId = h.PartId, Name = h.Name, Unit = h.Unit, Quantity = h.Quantity,
            });

        var vmToEntity = new Dictionary<ProjectTaskViewModel, ProjectTask>();
        foreach (var t in Tasks)
        {
            var taskEntity = new ProjectTask
            {
                Name = t.Name, StartDate = t.StartDate, DurationDays = t.IsSplit ? t.DurationDays : t.IsHourly ? ProjectTask.DaysFor(t.StartDate, t.DurationHours) : t.DurationDays,
                Parts = t.Parts,
                DurationHours = t.DurationHours, SortOrder = t.SortOrder,
                IsPhase = t.IsPhase, IsMilestone = t.IsMilestone, PercentComplete = t.PercentComplete, Owner = t.Owner, Status = t.Status,
                Notes = t.Notes, EstimatedHours = t.EstimatedHours, BaselineStart = t.BaselineStart, BaselineEnd = t.BaselineEnd,
                CriticalOverride = t.CriticalOverride, Color = t.Color ?? "",
                LockedDate = t.LockedDate && !t.IsPhase, ActualFinish = t.PercentComplete >= 100 ? t.ActualFinish : null,
            };
            if (t.FromAssembly != null && paToEntity.TryGetValue(t.FromAssembly, out var tpa)) taskEntity.ProjectAssembly = tpa;
            if (t.FromComponent != null && pcToEntity.TryGetValue(t.FromComponent, out var tpc)) taskEntity.ProjectComponent = tpc;
            taskEntity.SourceComponentId = t.SourceComponentId; taskEntity.SourceStep = t.SourceStep ?? ""; taskEntity.SourcePieces = t.SourcePieces;
            entity.Tasks.Add(taskEntity);
            vmToEntity[t] = taskEntity;
        }

        bool wasNew = _id == null;
        if (wasNew) db.Projects.Add(entity);
        db.SaveChanges(); // assigns Ids to new task entities
        stagesSaved();

        // Second pass: resolve predecessor Ids now that everything has a real Id.
        foreach (var t in Tasks)
        {
            var deps = t.Deps.Where(d => vmToEntity.ContainsKey(d.Task)).Select(d => new TaskDependency(vmToEntity[d.Task].Id, d.Type, d.Lag)).ToList();
            vmToEntity[t].DependsOnTaskId = deps.Count > 0 ? deps[0].TaskId : null;
            vmToEntity[t].DependencySpec = ProjectTask.BuildSpec(deps);
            if (t.Phase != null && vmToEntity.TryGetValue(t.Phase, out var phEntity))
                vmToEntity[t].ParentTaskId = phEntity.Id;
        }
        db.SaveChanges();

        if (wasNew) _id = entity.Id;
        SyncHardwareReservations(db, entity.Id);

        // The whole shop is planned again: this project and every other one sharing the shop's people.
        try { ShopScheduler.RunAll(); } catch (Exception ex) { App.LogError(ex); ScheduleCascadeService.Recalculate(entity.Id); }

        // Reload computed start dates back into the VM collection so the Gantt view reflects the cascade.
        // (AsNoTracking: this context still tracks the tasks with their pre-cascade dates, and a
        // tracked query would hand those stale copies back instead of what the cascade saved.)
        var refreshed = db.ProjectTasks.AsNoTracking().Where(t => t.ProjectId == entity.Id).ToDictionary(t => t.Id);
        foreach (var t in Tasks)
        {
            if (vmToEntity.TryGetValue(t, out var e) && refreshed.TryGetValue(e.Id, out var fresh))
            {
                t.Id = fresh.Id;
                if (fresh.Parts != (t.Parts ?? "")) t.SetParts(fresh.Parts);
                t.StartDate = fresh.StartDate;
                t.DurationHours = fresh.DurationHours;
                t.DurationDays = fresh.DurationDays;
                t.ActualFinish = fresh.ActualFinish;
                e.StartDate = fresh.StartDate; e.DurationHours = fresh.DurationHours; e.DurationDays = fresh.DurationDays; e.Parts = fresh.Parts;
            }
        }
        // Cascade may have moved tasks; stretch phases again and store that.
        FitPhases();
        foreach (var t in Tasks.Where(t => t.IsPhase))
            if (vmToEntity.TryGetValue(t, out var ph)) { ph.StartDate = t.StartDate; ph.DurationDays = t.DurationDays; ph.PercentComplete = t.PercentComplete; }
        db.SaveChanges();
        CreateInvoiceCommand.RaiseCanExecuteChanged();
        CreateEstimateCommand.RaiseCanExecuteChanged();
        RefreshFinance();

        AddAttachmentCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
        TasksChanged?.Invoke();
        VersionSaved(entity);
        Saved?.Invoke();
        return true;
    }

    /// <summary>Kinds of file added on the project (each goes in its own folder in the project's folder).</summary>
    public string[] AttachmentKinds { get; } = { "Drawings", "Field Reports", "Site Visit Reports", "Hardware Lists", "Photos", "Other" };
    private string _attachmentKind = "Drawings";
    public string AttachmentKind { get => _attachmentKind; set => Set(ref _attachmentKind, value); }

    private void AddAttachment()
    {
        if (_id is not int projectId) return;

        var dlg = new OpenFileDialog
        {
            Title = "Add to " + AttachmentKind,
            Filter = AttachmentKind == "Drawings"
                ? "Drawings (*.dwg;*.dxf;*.pdf)|*.dwg;*.dxf;*.pdf|All files (*.*)|*.*"
                : AttachmentKind == "Photos" ? "Photos (*.jpg;*.jpeg;*.png;*.heic)|*.jpg;*.jpeg;*.png;*.heic|All files (*.*)|*.*"
                : "PDF and Office files (*.pdf;*.docx;*.xlsx)|*.pdf;*.docx;*.xlsx|All files (*.*)|*.*",
            Multiselect = true,
        };
        if (dlg.ShowDialog() != true) return;
        foreach (var file in dlg.FileNames) AddAttachmentFile(projectId, file);
    }

    private void AddAttachmentFile(int projectId, string source)
    {
        var relPath = AttachmentFileService.CopyIntoFolder(AppDbContext.ProjectFolder(projectId, AttachmentKind), source);

        using var db = new AppDbContext();
        var attachment = new ProjectAttachment
        {
            ProjectId = projectId,
            FileName = Path.GetFileName(source),
            Category = AttachmentKind,
            RelativePath = relPath,
            AddedAt = DateTime.Now
        };
        db.ProjectAttachments.Add(attachment);
        db.SaveChanges();

        Attachments.Add(new AttachmentViewModel
        {
            Id = attachment.Id,
            FileName = attachment.FileName,
            Category = attachment.Category,
            RelativePath = attachment.RelativePath,
            AddedAt = attachment.AddedAt
        });
    }

    private void RemoveAttachment()
    {
        if (SelectedAttachment == null) return;
        var result = MessageBox.Show($"Remove attachment \"{SelectedAttachment.FileName}\"?", "Confirm",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.ProjectAttachments.Find(SelectedAttachment.Id);
        if (entity != null)
        {
            AttachmentFileService.Delete(entity.RelativePath);
            db.ProjectAttachments.Remove(entity);
            db.SaveChanges();
        }
        Attachments.Remove(SelectedAttachment);
    }

    private void OpenAttachment()
    {
        if (SelectedAttachment == null) return;
        var full = AttachmentFileService.FullPath(SelectedAttachment.RelativePath);
        if (!File.Exists(full))
        {
            MessageBox.Show("That file could not be found on disk.", "Missing file", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        MettleShopManager.Services.SafeOpen.Open(full);
    }

    public int? SavedProjectId => _id;
}

public class SheetLineItem : ViewModelBase
{
    public event Action? Changed;
    private string _category = "Materials";
    public string Category { get => _category; set { Set(ref _category, value); Changed?.Invoke(); } }
    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }
    private decimal _qty = 1;
    public decimal Qty { get => _qty; set { Set(ref _qty, value); OnPropertyChanged(nameof(Amount)); Changed?.Invoke(); } }
    private string _unit = "ea";
    public string Unit { get => _unit; set => Set(ref _unit, value); }
    private decimal _unitCost;
    public decimal UnitCost { get => _unitCost; set { Set(ref _unitCost, value); OnPropertyChanged(nameof(Amount)); Changed?.Invoke(); } }
    public decimal Amount => Qty * UnitCost;

    public ProjectSheetLine ToModel(int order) => new()
    {
        SortOrder = order, Category = Category, Description = Description.Trim(), Qty = Qty, Unit = Unit.Trim(), UnitCost = UnitCost,
    };
}
