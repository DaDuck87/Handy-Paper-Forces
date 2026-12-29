using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace MettleShopManager.ViewModels;

public class WoTaskRow : ViewModelBase
{
    private string _text = "";
    public string Text { get => _text; set => Set(ref _text, value); }
    private bool _done;
    public bool Done { get => _done; set => Set(ref _done, value); }
}

public class WoPhotoRow : ViewModelBase
{
    public int Id { get; set; }
    public string Kind { get; set; } = "Before";
    public string RelativePath { get; set; } = "";
    private string _caption = "";
    public string Caption { get => _caption; set => Set(ref _caption, value); }
    public string FullPath => Path.Combine(AppDbContext.FilesFolder, RelativePath);
    public BitmapImage? Thumb
    {
        get
        {
            try
            {
                if (!File.Exists(FullPath)) return null;
                var img = new BitmapImage();
                img.BeginInit();
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.DecodePixelWidth = 240;
                img.UriSource = new Uri(FullPath);
                img.EndInit();
                img.Freeze();
                return img;
            }
            catch { return null; }
        }
    }
}

public class TimeRow
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string Employee { get; set; } = "";
    public string Note { get; set; } = "";
    public decimal Hours { get; set; }
    public decimal Rate { get; set; }
    public decimal Cost => Math.Round(Hours * Rate, 2, System.MidpointRounding.AwayFromZero);
    public string ChargedTo { get; set; } = "";
}

/// <summary>The old app's work order editor: customer &amp; job, scheduling, work to be done (checklist),
/// employee time, materials, notes, before/after photos, customer sign-off, print and invoice.</summary>
public class WorkOrderEditViewModel : ViewModelBase
{
    private int? _id;
    public bool IsSaved => _id != null;
    public int? SavedId => _id;

    private int _number;
    public int Number { get => _number; set => Set(ref _number, value); }

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    public ObservableCollection<Client?> Clients { get; } = new();
    private Client? _selectedClient;
    public Client? SelectedClient { get => _selectedClient; set => Set(ref _selectedClient, value); }

    public ObservableCollection<Project?> Projects { get; } = new();
    private Project? _selectedProject;
    public Project? SelectedProject { get => _selectedProject; set => Set(ref _selectedProject, value); }

    private string _job = "";
    public string Job { get => _job; set => Set(ref _job, value); }
    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }

    public string[] StatusOptions => WorkOrder.Statuses;
    private string _status = "New";
    public string Status { get => _status; set => Set(ref _status, value); }
    public string[] PriorityOptions { get; } = { "Low", "Normal", "High", "Urgent" };
    private string _priority = "Normal";
    public string Priority { get => _priority; set => Set(ref _priority, value); }

    private DateTime? _scheduledDate;
    public DateTime? ScheduledDate
    {
        get => _scheduledDate;
        set { if (Set(ref _scheduledDate, value) && value != null && Status == "New") Status = "Scheduled"; }
    }
    private string _assignedTo = "";
    public string AssignedTo { get => _assignedTo; set => Set(ref _assignedTo, value); }
    public ObservableCollection<string> Staff { get; } = new();
    private decimal _estimatedHours;
    public decimal EstimatedHours { get => _estimatedHours; set => Set(ref _estimatedHours, value); }

    private string _materials = "";
    public string Materials { get => _materials; set => Set(ref _materials, value); }
    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public ObservableCollection<WoTaskRow> Tasks { get; } = new();
    public ObservableCollection<WoPhotoRow> Photos { get; } = new();
    private WoPhotoRow? _selectedPhoto;
    public WoPhotoRow? SelectedPhoto { get => _selectedPhoto; set => Set(ref _selectedPhoto, value); }

    // Sign-off
    private byte[]? _signature;
    public byte[]? Signature { get => _signature; set { Set(ref _signature, value); OnPropertyChanged(nameof(SignaturePreview)); OnPropertyChanged(nameof(HasSignature)); } }
    public bool HasSignature => Signature is { Length: > 0 };
    public DateTime? SignedOn { get; private set; }
    public BitmapImage? SignaturePreview
    {
        get
        {
            if (!HasSignature) return null;
            using var ms = new MemoryStream(Signature!);
            var img = new BitmapImage();
            img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.StreamSource = ms; img.EndInit(); img.Freeze();
            return img;
        }
    }

    // Billing / costing
    public int? InvoiceNumber { get; private set; }
    public string InvoiceText => InvoiceNumber is int n ? $"Billed on invoice {n}" : "Not invoiced yet";
    public string SourceText { get; private set; } = "";

    // In-house production ("Make more")
    public string MakeNote { get; private set; } = "";
    public bool HasMakeNote => MakeNote != "";
    private int? _makeHousePartId;
    private decimal _makeQty;
    private bool _makeReceived;

    // Employee time on this work order
    public ObservableCollection<TimeRow> Time { get; } = new();
    public ObservableCollection<Employee> Employees { get; } = new();
    private Employee? _timeEmployee;
    public Employee? TimeEmployee { get => _timeEmployee; set => Set(ref _timeEmployee, value); }
    private DateTime _timeDate = DateTime.Today;
    public DateTime TimeDate { get => _timeDate; set => Set(ref _timeDate, value); }
    private string _timeHours = "";
    public string TimeHours { get => _timeHours; set => Set(ref _timeHours, value); }
    private string _timeNote = "";
    public string TimeNote { get => _timeNote; set => Set(ref _timeNote, value); }
    private TimeRow? _selectedTime;
    public TimeRow? SelectedTime { get => _selectedTime; set => Set(ref _selectedTime, value); }
    public string TimeSummary => TimeTotals + (_timeWaiting == 0 ? "" : $" · {_timeWaiting} change(s) waiting for approval");
    private string TimeTotals => Time.Count == 0 ? "No time recorded yet." :
        $"Total: {Time.Sum(t => t.Hours):0.##} h by {Time.Select(t => t.Employee).Distinct().Count()} employee(s)" + (PageAccess.CanSeeLaborCost ? $" · labor cost {Time.Sum(t => t.Cost):C}" : "");
    public string LaborRatesText { get; private set; } = "";

    public RelayCommand AddTaskCommand { get; }
    public RelayCommand RemoveTaskCommand { get; }
    public RelayCommand AddBeforePhotosCommand { get; }
    public RelayCommand AddAfterPhotosCommand { get; }
    public RelayCommand RemovePhotoCommand { get; }
    public RelayCommand OpenPhotoCommand { get; }
    public RelayCommand SignCommand { get; }
    public RelayCommand ClearSignatureCommand { get; }
    public RelayCommand AddTimeCommand { get; }
    public RelayCommand DeleteTimeCommand { get; }
    public RelayCommand PrintCommand { get; }
    public RelayCommand CreateInvoiceCommand { get; }

    public WorkOrderEditViewModel(int? id, int? presetProjectId)
    {
        _id = id;
        RememberVersion<WorkOrder>(_id);
        using var db = new AppDbContext();
        Clients.Add(null);
        foreach (var c in db.Clients.ToList().OrderBy(c => c.Name)) Clients.Add(c);
        Projects.Add(null);
        foreach (var p in db.Projects.OrderBy(p => p.Name).ToList()) Projects.Add(p);
        foreach (var e in db.Employees.Where(e => e.Active).OrderBy(e => e.Name).ToList()) { Employees.Add(e); Staff.Add(e.Name); }
        _timeEmployee = Employees.FirstOrDefault();
        var co = db.Companies.Find(1) ?? new Company();
        LaborRatesText = $"Job labor is charged at {co.LaborRate1:C}/hr for the first person on the job and {co.LaborRate2:C}/hr for each additional person (Settings > General).";

        if (id is int woId)
        {
            var wo = db.WorkOrders.Include(w => w.Tasks).Include(w => w.Photos).Include(w => w.MakeHousePart).First(w => w.Id == woId);
            Number = wo.Number; Date = wo.Date; Job = wo.Job; Description = wo.Description;
            _status = WorkOrder.Statuses.Contains(wo.Status) ? wo.Status : "New";
            _priority = string.IsNullOrWhiteSpace(wo.Priority) ? "Normal" : wo.Priority;
            Notes = wo.Notes; _scheduledDate = wo.ScheduledDate; AssignedTo = wo.AssignedTo;
            EstimatedHours = wo.EstimatedHours; Materials = wo.Materials;
            _signature = wo.SignatureImage; SignedOn = wo.SignedOn;
            _selectedClient = Clients.FirstOrDefault(c => c != null && c.Id == wo.ClientId);
            _selectedProject = Projects.FirstOrDefault(p => p != null && p.Id == wo.ProjectId);
            foreach (var t in wo.Tasks.OrderBy(t => t.SortOrder)) Tasks.Add(new WoTaskRow { Text = t.Text, Done = t.Done });
            foreach (var ph in wo.Photos.OrderBy(p => p.Id)) Photos.Add(new WoPhotoRow { Id = ph.Id, Kind = ph.Kind, RelativePath = ph.RelativePath, Caption = ph.Caption });
            InvoiceNumber = db.Documents.Where(d => d.Type == DocType.Invoice && d.WorkOrderId == woId).Select(d => (int?)d.Number).FirstOrDefault();
            if (wo.SourceEstimateId is int est)
                SourceText = $"From estimate EST:{db.Documents.Where(d => d.Id == est).Select(d => d.Number).FirstOrDefault()}";
            _makeHousePartId = wo.MakeHousePartId; _makeQty = wo.MakeQty; _makeReceived = wo.MakeReceived;
            if (wo.MakeHousePart != null)
                MakeNote = $"This work order makes {wo.MakeQty:0.##} x {wo.MakeHousePart.PartNumber} {wo.MakeHousePart.Name} in-house. " +
                           $"Set it to Completed and Save to add the finished parts to stock{(wo.MakeReceived ? " (already added)" : "")}.";
            LoadTime(db);
        }
        else
        {
            Number = DocNumbers.Next(db.UsedNumbers("WorkOrder"));
            _selectedProject = Projects.FirstOrDefault(p => p != null && p.Id == presetProjectId);
        }

        AddTaskCommand = new RelayCommand(() => Tasks.Add(new WoTaskRow()));
        RemoveTaskCommand = new RelayCommand(p => { if (p is WoTaskRow t) Tasks.Remove(t); });
        AddBeforePhotosCommand = new RelayCommand(() => AddPhotos("Before"), () => IsSaved);
        AddAfterPhotosCommand = new RelayCommand(() => AddPhotos("After"), () => IsSaved);
        RemovePhotoCommand = new RelayCommand(RemovePhoto, () => SelectedPhoto != null);
        OpenPhotoCommand = new RelayCommand(() =>
        {
            if (SelectedPhoto != null && File.Exists(SelectedPhoto.FullPath))
                MettleShopManager.Services.Shell.Open(SelectedPhoto.FullPath);
        }, () => SelectedPhoto != null);
        SignCommand = new RelayCommand(Sign);
        ClearSignatureCommand = new RelayCommand(() => { Signature = null; SignedOn = null; }, () => HasSignature);
        AddTimeCommand = new RelayCommand(AddTime, () => IsSaved);
        DeleteTimeCommand = new RelayCommand(DeleteTime, () => SelectedTime != null);
        PrintCommand = new RelayCommand(Print);
        CreateInvoiceCommand = new RelayCommand(CreateInvoice, () => InvoiceNumber == null && PageAccess.CanCreateInvoices);
    }

    private int _timeWaiting;

    private void LoadTime(AppDbContext db)
    {
        Time.Clear();
        if (_id is not int woId) return;
        _timeWaiting = TimeChangeService.Waiting(db).Count(c => c.OldWorkOrderId == woId || c.NewWorkOrderId == woId);
        var all = db.TimeClockEntries.ToList();
        var rates = LaborCostService.BuildRates(all, db.WorkOrders.ToList(), db.Companies.Find(1) ?? new Company());
        var names = db.Employees.ToDictionary(e => e.Id, e => e.Name);
        foreach (var t in all.Where(t => t.WorkOrderId == woId && t.Hours > 0).OrderByDescending(t => t.ClockIn))
            Time.Add(new TimeRow
            {
                Id = t.Id, Date = t.ClockIn.Date, Employee = names.TryGetValue(t.EmployeeId, out var n) ? n : "Removed employee",
                Note = t.Notes, Hours = Math.Round(t.Hours, 2, System.MidpointRounding.AwayFromZero), Rate = rates.TryGetValue(t.Id, out var r) ? r : 0,
            });
        OnPropertyChanged(nameof(TimeSummary));
    }

    private void AddTime()
    {
        if (!PageAccess.CanManageTime || _id is not int woId) return;
        if (TimeEmployee == null || !decimal.TryParse(TimeHours, out var h) || h <= 0)
        {
            MessageBox.Show("Pick an employee and enter the hours worked.", "Add time", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var day = TimeDate.Date.AddHours(8);
        if (TimeChangeService.RequestAdd(new TimeValues(TimeEmployee.Id, day, day, h, woId, null, TimeNote.Trim())) is string problem)
        {
            MessageBox.Show(problem, "Add time", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        TimeHours = ""; TimeNote = "";
        using var db = new AppDbContext();
        LoadTime(db);
        MessageBox.Show(TimeChangeService.SentText, "Add time", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void DeleteTime()
    {
        if (!PageAccess.CanManageTime || SelectedTime == null) return;
        if (Views.TextPromptWindow.Ask(null, "Delete time entry", TimeChangeService.DeletePrompt, "Send for approval") is not string why) return;
        var problem = TimeChangeService.RequestDelete(SelectedTime.Id, why);
        using var db = new AppDbContext();
        LoadTime(db);
        MessageBox.Show(problem ?? TimeChangeService.SentText, "Delete time entry", MessageBoxButton.OK, problem == null ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void AddPhotos(string kind)
    {
        if (_id is not int woId) return;
        var dlg = new OpenFileDialog { Multiselect = true, Filter = "Images (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp" };
        if (dlg.ShowDialog() != true) return;
        var folder = Path.Combine(AppDbContext.FilesFolder, "workorders", woId.ToString());
        Directory.CreateDirectory(folder);
        using var db = new AppDbContext();
        foreach (var f in dlg.FileNames)
        {
            var name = $"{kind.ToLowerInvariant()}-{Guid.NewGuid():N}{Path.GetExtension(f)}";
            File.Copy(f, Path.Combine(folder, name));
            var rel = Path.Combine("workorders", woId.ToString(), name);
            var ph = new WorkOrderPhoto { WorkOrderId = woId, Kind = kind, RelativePath = rel };
            db.WorkOrderPhotos.Add(ph);
            db.SaveChanges();
            Photos.Add(new WoPhotoRow { Id = ph.Id, Kind = kind, RelativePath = rel });
        }
    }

    private void RemovePhoto()
    {
        if (SelectedPhoto == null) return;
        using var db = new AppDbContext();
        var ph = db.WorkOrderPhotos.Find(SelectedPhoto.Id);
        if (ph != null) { db.WorkOrderPhotos.Remove(ph); db.SaveChanges(); }
        AttachmentFileService.Delete(SelectedPhoto.RelativePath); // refuses paths outside the files folder
        Photos.Remove(SelectedPhoto);
    }

    private void Sign()
    {
        var name = SelectedClient?.Contact ?? SelectedClient?.Name ?? "";
        var win = new Views.SignatureWindow(name) { Owner = Application.Current.MainWindow };
        if (win.ShowDialog() != true) return;
        Signature = win.SignatureImage;
        SignedOn = DateTime.Today;
    }

    public string? Save()
    {
        if (string.IsNullOrWhiteSpace(Job)) return "Job location / title is required.";
        using var db = new AppDbContext();
        var entity = _id is int id ? db.WorkOrders.Include(w => w.Tasks).Include(w => w.Photos).First(w => w.Id == id) : new WorkOrder();
        if (!VersionOk(db, entity, "work order")) return Services.EditConflict.NotSaved;
        var wasCompleted = entity.Status == "Completed";
        if (_id == null) Number = NumberGuard.Free(Number, db.UsedNumbers("WorkOrder"), "Work order");

        entity.Number = Number;
        entity.Date = Date;
        entity.ClientId = SelectedClient?.Id;
        entity.ProjectId = SelectedProject?.Id;
        entity.Job = Job.Trim();
        entity.Description = Description.Trim();
        entity.Status = Status;
        entity.Priority = Priority;
        entity.ScheduledDate = ScheduledDate;
        entity.AssignedTo = AssignedTo.Trim();
        entity.EstimatedHours = EstimatedHours;
        entity.Materials = Materials.Trim();
        entity.Notes = Notes.Trim();
        entity.SignatureImage = Signature;
        entity.SignedOn = SignedOn;
        if (Status == "Completed" && !wasCompleted) entity.CompletedOn = DateTime.Today;
        entity.Tasks.Clear();
        int n = 0;
        foreach (var t in Tasks.Where(t => !string.IsNullOrWhiteSpace(t.Text)))
            entity.Tasks.Add(new WorkOrderTask { Text = t.Text.Trim(), Done = t.Done, SortOrder = n++ });
        foreach (var ph in entity.Photos)
        {
            var row = Photos.FirstOrDefault(p => p.Id == ph.Id);
            if (row != null) ph.Caption = row.Caption.Trim();
        }

        if (_id == null) db.WorkOrders.Add(entity);
        db.SaveChanges(); VersionSaved(entity);
        _id = entity.Id;

        // Completing a "make parts" work order adds the finished parts to stock (once). Issuing the
        // components, receiving the parts and marking the order received happen all together or not at all.
        if (Status == "Completed" && entity.MakeHousePartId is int hp && !entity.MakeReceived && entity.MakeQty > 0)
        {
            string msg;
            try
            {
                msg = AppDbContext.Batch(() =>
                {
                    using var db2 = new AppDbContext();
                    var w2 = db2.WorkOrders.Find(entity.Id);
                    if (w2 == null || w2.MakeReceived) return "These parts were already added to stock.";
                    var m = ReceiveMadeParts(entity.Number, hp, entity.MakeQty);
                    w2.MakeReceived = true;
                    db2.SaveChanges();
                    return m;
                });
                _makeReceived = true;
            }
            catch (Exception ex)
            {
                msg = "The work order was saved, but the parts were NOT added to stock (nothing in stock changed):\n\n" + ex.Message +
                      "\n\nSave the work order again to retry.";
            }
            MessageBox.Show(msg, "Parts added to stock", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        OnPropertyChanged(nameof(IsSaved));
        AddBeforePhotosCommand.RaiseCanExecuteChanged();
        return null;
    }

    /// <summary>Issues the BOM components (when there's enough on hand) and receives the finished house part.</summary>
    public static string ReceiveMadeParts(int woNumber, int housePartId, decimal qty)
    {
        using var db = new AppDbContext();
        var hp = db.HouseParts.Include(h => h.BomItems).ThenInclude(b => b.ComponentPart)
            .Include(h => h.BomItems).ThenInclude(b => b.ComponentHousePart).FirstOrDefault(h => h.Id == housePartId);
        if (hp == null) return "The part this work order makes no longer exists.";
        var notes = new List<string>();
        // Old app's receiveMade: components are issued with their scrap allowance, taken from
        // whichever locations hold them (largest first), and the finished parts are received at
        // their rolled-up BOM cost.
        var stock = new StockCalculator(db);
        foreach (var b in hp.BomItems)
        {
            var need = qty * b.QuantityWithScrap;
            int? pid = b.ComponentPart?.Id, hid = b.ComponentPart == null ? b.ComponentHousePart?.Id : null;
            var label = b.ComponentPart?.ToString() ?? b.ComponentHousePart?.PartNumber;
            if (stock.Get(pid, hid) == null) continue;
            // Whatever is on hand is used now (largest locations first); the rest goes on backorder.
            var (_, back) = InventoryTransactionService.IssueOrBackorder(pid, hid, need, null, $"WO WO:{woNumber}", $"Used to make {hp.PartNumber}");
            if (back > 0)
                notes.Add($"Only part of {label} was on hand: {back:0.###} put on backorder (need {need:0.###}).");
        }
        if (InventoryTransactionService.Post(null, hp.Id, "Receipt", qty, $"WO WO:{woNumber}", "Made in-house", "MAIN", stock.RollCost(hp.Id)) is string filled)
            notes.Add("Backorders filled from these parts:\n" + filled);
        return $"Added {qty:0.##} x {hp.PartNumber} {hp.Name} to stock." + (notes.Count > 0 ? "\n\n" + string.Join("\n", notes) : "");
    }

    private void Print()
    {
        var err = Save();
        if (err != null) { MessageBox.Show(err, "Missing info"); return; }
        try
        {
            var path = WorkOrderPdfBuilder.Generate(_id!.Value);
            MettleShopManager.Services.Shell.Open(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not create the PDF: {ex.Message}", "Print / PDF");
        }
    }

    private void CreateInvoice()
    {
        var err = Save();
        if (err != null) { MessageBox.Show(err, "Missing info"); return; }
        using var db = new AppDbContext();
        var client = SelectedClient != null ? db.Clients.Find(SelectedClient.Id) : null;
        var co = db.Companies.Find(1) ?? new Company();
        var inv = new Document
        {
            Type = DocType.Invoice,
            Number = DocNumbers.Next(db.UsedNumbers(DocType.Invoice)),
            Date = DateTime.Today, ClientId = client?.Id,
            CustomerName = client?.Name ?? "", CustomerCompany = client?.Company ?? "", CustomerContact = client?.Contact ?? "",
            CustomerAddress = client?.Address ?? "", CustomerPhone = client?.Phone ?? "", CustomerEmail = client?.Email ?? "",
            Job = Job, ProjectId = SelectedProject?.Id, WorkOrderId = _id,
            Notes = string.IsNullOrWhiteSpace(co.Name) ? "Thank you for your business." : $"Thank you for choosing {co.Name}.",
        };
        inv.Items.Add(new DocItem { Category = "Labor / Service", Description = string.IsNullOrWhiteSpace(Description) ? "Work performed" : Description, Qty = 1, Rate = 0 });
        db.Documents.Add(inv);
        db.SaveChanges();
        InvoiceNumber = inv.Number;
        OnPropertyChanged(nameof(InvoiceText));
        new Views.DocumentEditWindow(DocType.Invoice, inv.Id) { Owner = Application.Current.MainWindow }.ShowRecord();
    }
}
