using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace HandyPaperForces.ViewModels;

public class DocumentEditViewModel : ViewModelBase
{
    private int? _id;
    public DocType Type { get; }
    public bool IsSaved => _id != null;

    public int Number { get; private set; }

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    private DateTime? _due;
    public DateTime? Due { get => _due; set { if (Set(ref _due, value)) OnPropertyChanged(nameof(Terms)); } }

    public ObservableCollection<Client> Clients { get; } = new();

    private Client? _selectedClient;
    public Client? SelectedClient
    {
        get => _selectedClient;
        set
        {
            if (Set(ref _selectedClient, value) && value != null)
            {
                // Snapshot the client's info onto the document; still editable afterward.
                CustomerName = string.IsNullOrWhiteSpace(value.DisplayName) ? value.Company : value.DisplayName;
                CustomerCompany = value.Company;
                CustomerContact = value.Contact;
                CustomerAddress = value.Address;
                CustomerPhone = value.Phone;
                CustomerEmail = value.Email;
            }
        }
    }

    private string _customerName = "";
    public string CustomerName { get => _customerName; set => Set(ref _customerName, value); }

    private string _customerAddress = "";
    public string CustomerAddress { get => _customerAddress; set => Set(ref _customerAddress, value); }

    private string _customerPhone = "";
    public string CustomerPhone { get => _customerPhone; set => Set(ref _customerPhone, value); }

    private string _customerEmail = "";
    public string CustomerEmail { get => _customerEmail; set => Set(ref _customerEmail, value); }

    private string _customerCompany = "";
    public string CustomerCompany { get => _customerCompany; set => Set(ref _customerCompany, value); }
    private string _customerContact = "";
    public string CustomerContact { get => _customerContact; set => Set(ref _customerContact, value); }

    // ---- Links ----
    public ObservableCollection<Project?> Projects { get; } = new();
    private Project? _selectedProject;
    public Project? SelectedProject { get => _selectedProject; set => Set(ref _selectedProject, value); }
    public ObservableCollection<WorkOrder?> WorkOrders { get; } = new();
    private WorkOrder? _selectedWorkOrder;
    public WorkOrder? SelectedWorkOrder { get => _selectedWorkOrder; set => Set(ref _selectedWorkOrder, value); }
    private int? _sourceEstimateId;

    // ---- Tax & deposit ----
    public string[] TaxOptionNames { get; } = Document.TaxOptions.Select(t => $"{t.Name} ({t.Rate:0.##}%)").ToArray();
    private string _taxOptionName = "No Tax (0%)";
    public string TaxOptionName
    {
        get => _taxOptionName;
        set { if (Set(ref _taxOptionName, value)) RecalcTotal(); }
    }
    public string TaxOption => Document.TaxOptions.FirstOrDefault(t => TaxOptionName.StartsWith(t.Name + " (")).Name ?? "No Tax";
    public decimal TaxRate => Document.TaxOptions.FirstOrDefault(t => t.Name == TaxOption).Rate;
    private decimal _depositPct;
    public decimal DepositPct { get => _depositPct; set { if (Set(ref _depositPct, value)) RecalcTotal(); } }
    public bool IsEstimate => Type == DocType.Estimate;
    public bool IsInvoice => Type == DocType.Invoice;

    public string Terms => Type == DocType.Estimate
        ? "Payment is due by the date on the Invoice."
        : Due.HasValue ? $"Payment is due by {Due.Value:MM/dd/yyyy}." : "Payment is due upon receipt.";

    // ---- Conversions (estimates) ----
    public RelayCommand ConvertToInvoiceCommand { get; }
    public RelayCommand ConvertToWorkOrderCommand { get; }
    /// <summary>Old app: the "Time &amp; Parts Estimate" panel inside an estimate. Opens (or makes) the time estimate tied to this estimate.</summary>
    public RelayCommand TimeEstimateCommand { get; }
    public RelayCommand ConvertToProjectCommand { get; }
    public RelayCommand SavePdfAndEmailCommand { get; }
    public RelayCommand RepeatMonthlyCommand { get; }
    /// <summary>Raised after a conversion so the window can close / refresh.</summary>
    public event Action<string>? Converted;

    private string _job = "";
    public string Job { get => _job; set => Set(ref _job, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public string[] StatusOptions { get; }

    private string _status;
    public string Status { get => _status; set => Set(ref _status, value); }

    public ObservableCollection<DocItemEditViewModel> Items { get; } = new();

    public decimal Subtotal => Items.Sum(i => i.Amount);
    public decimal Tax => Math.Round(Subtotal * TaxRate / 100m, 2);
    public decimal Total => Subtotal + Tax;
    public decimal DepositAmount => Math.Round(Total * DepositPct / 100m, 2);
    // Job costs for this invoice (owners): billed, expenses, labor, profit.
    public string JobCostText
    {
        get
        {
            if (Type != DocType.Invoice || _id is not int id || !Services.CurrentSession.IsAdmin) return "";
            try
            {
                var row = JobCostData.Build(Date.Year).Invoices.FirstOrDefault(r => r.Invoice.Id == id);
                return row == null ? "" : $"Job costs · Billed {row.Billed:C} · Expenses {row.Expenses:C} · Labor {row.Labor:C} · Profit {row.Profit:C}";
            }
            catch { return ""; }
        }
    }
    public bool HasJobCost => JobCostText != "";

    public string TaxLine => $"{TaxOption} ({TaxRate:0.##}%): {Tax:C}";

    public RelayCommand AddItemCommand { get; }

    // "From price list": saved services/materials (Settings > Price list).
    public ObservableCollection<PriceListItem> PriceList { get; } = new();
    private PriceListItem? _selectedPriceItem;
    public PriceListItem? SelectedPriceItem { get => _selectedPriceItem; set => Set(ref _selectedPriceItem, value); }
    public bool HasPriceList => PriceList.Count > 0;
    public RelayCommand AddFromPriceListCommand { get; }
    public RelayCommand RemoveItemCommand { get; }

    // ---- Expense <-> Invoice billing sync (Invoices only) ----
    public RelayCommand AddUnbilledExpensesCommand { get; }
    private readonly System.Collections.Generic.List<int> _pendingBilledExpenseIds = new();

    private DocItemEditViewModel? _selectedItem;
    public DocItemEditViewModel? SelectedItem
    {
        get => _selectedItem;
        set => Set(ref _selectedItem, value);
    }

    // ---- Payments received (Invoices only) ----
    public ObservableCollection<PaymentEditViewModel> Payments { get; } = new();
    public decimal AmountPaid => Payments.Sum(p => p.Amount);
    public decimal Balance => Math.Max(Total - AmountPaid, 0);   // old app: never below zero

    // ---- Paid invoices are locked (Ryan's rule): only the payments can change until they no longer cover the total. ----
    private bool _lockedAtLoad;
    private bool FullyPaid => Type == DocType.Invoice && Payments.Count > 0 && Total > 0 && AmountPaid >= Total - 0.005m;
    public bool IsLocked => _lockedAtLoad && FullyPaid;
    public bool IsEditable => !IsLocked;

    // ---- Overpayments become client credit ----
    public decimal Overpaid => Type == DocType.Invoice ? Math.Max(0, AmountPaid - Total) : 0;
    public bool IsOverpaid => Overpaid > 0.005m;
    public string OverpaidText => $"Overpaid by {Overpaid:C}. The extra is kept as credit for this client and can be applied to their other invoices.";
    private decimal _clientCreditBase;
    public decimal ClientCredit => Math.Max(0, _clientCreditBase - Payments.Where(p => p.Method == CreditService.Method).Sum(p => p.Amount));
    public bool CanApplyCredit => Type == DocType.Invoice && !IsLocked && ClientCredit > 0.005m && Balance > 0.005m;
    public string ClientCreditText => $"This client has {ClientCredit:C} of credit from overpayments.";
    public RelayCommand ApplyCreditCommand { get; }
    private bool _paymentsTouched;

    public RelayCommand AddPaymentCommand { get; }
    public RelayCommand RemovePaymentCommand { get; }

    private PaymentEditViewModel? _selectedPayment;
    public PaymentEditViewModel? SelectedPayment
    {
        get => _selectedPayment;
        set => Set(ref _selectedPayment, value);
    }

    // ---- Recurring invoices (Invoices only) ----
    private bool _isRecurring;
    public bool IsRecurring
    {
        get => _isRecurring;
        set
        {
            // Turning repeat on: the next copy is due one cycle after this invoice, not today
            // (a next date of today made a duplicate of this invoice at the next start-up).
            if (Set(ref _isRecurring, value) && value && (NextRunDate == null || NextRunDate <= Date))
                NextRunDate = RecurringInvoiceService.Advance(Date, RecurrenceFrequency);
        }
    }

    public static readonly string[] Frequencies = { "Weekly", "Monthly", "Every 2 months", "Quarterly", "Every 6 months", "Yearly" };
    public string[] RecurrenceFrequencyOptions => Frequencies;

    private string _recurrenceFrequency = "Monthly";
    public string RecurrenceFrequency { get => _recurrenceFrequency; set => Set(ref _recurrenceFrequency, value); }

    private DateTime? _nextRunDate = DateTime.Today;
    public DateTime? NextRunDate { get => _nextRunDate; set => Set(ref _nextRunDate, value); }

    // ---- File attachments (Estimates only) ----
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

    // ---- Signature capture ----
    private byte[]? _signatureImage;
    public byte[]? SignatureImage
    {
        get => _signatureImage;
        set { Set(ref _signatureImage, value); OnPropertyChanged(nameof(SignaturePreview)); OnPropertyChanged(nameof(HasSignature)); }
    }
    public bool HasSignature => SignatureImage is { Length: > 0 };

    public BitmapImage? SignaturePreview
    {
        get
        {
            if (SignatureImage == null || SignatureImage.Length == 0) return null;
            using var ms = new MemoryStream(SignatureImage);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = ms;
            img.EndInit();
            img.Freeze();
            return img;
        }
    }

    private string _signedByName = "";
    public string SignedByName { get => _signedByName; set => Set(ref _signedByName, value); }

    private DateTime? _signedAt;
    public DateTime? SignedAt { get => _signedAt; set => Set(ref _signedAt, value); }

    public RelayCommand CaptureSignatureCommand { get; }
    public RelayCommand ClearSignatureCommand { get; }

    // ---- Print / PDF export ----
    public RelayCommand PrintCommand { get; }

    public DocumentEditViewModel(DocType type, int? id, int? presetClientId = null)
    {
        Type = type;
        _id = id;
        RememberVersion<Document>(_id);
        StatusOptions = type == DocType.Invoice
            ? new[] { "Draft", "Sent", "Paid" }
            : new[] { "Draft", "Sent", "Approved", "Converted" };
        _status = StatusOptions[0];

        using var db = new AppDbContext();
        foreach (var c in db.Clients.OrderBy(c => c.Company))
            Clients.Add(c);
        Projects.Add(null);
        foreach (var p in db.Projects.OrderBy(p => p.Name).ToList()) Projects.Add(p);
        WorkOrders.Add(null);
        foreach (var w in db.WorkOrders.Include(w => w.Client).OrderByDescending(w => w.Number).ToList()) WorkOrders.Add(w);

        if (id is int docId)
        {
            var doc = db.Documents
                .Include(d => d.Items)
                .Include(d => d.Payments)
                .Include(d => d.Attachments)
                .First(d => d.Id == docId);

            Number = doc.Number;
            Date = doc.Date;
            Due = doc.Due;
            Job = doc.Job;
            Notes = doc.Notes;
            Status = doc.Status;
            CustomerName = doc.CustomerName;
            CustomerAddress = doc.CustomerAddress;
            CustomerPhone = doc.CustomerPhone;
            CustomerEmail = doc.CustomerEmail;
            CustomerCompany = doc.CustomerCompany;
            CustomerContact = doc.CustomerContact;
            _selectedProject = Projects.FirstOrDefault(p => p != null && p.Id == doc.ProjectId);
            _selectedWorkOrder = WorkOrders.FirstOrDefault(w => w != null && w.Id == doc.WorkOrderId);
            _sourceEstimateId = doc.SourceEstimateId;
            _taxOptionName = TaxOptionNames.FirstOrDefault(n => n.StartsWith((doc.TaxOption ?? "No Tax") + " (")) ?? TaxOptionNames[0];
            _depositPct = doc.DepositPct;
            if (doc.ClientId is int cid)
                _selectedClient = Clients.FirstOrDefault(c => c.Id == cid);

            IsRecurring = doc.IsRecurring;
            RecurrenceFrequency = doc.RecurrenceFrequency;
            NextRunDate = doc.NextRunDate ?? DateTime.Today;

            SignatureImage = doc.SignatureImage;
            SignedByName = doc.SignedByName;
            SignedAt = doc.SignedAt;

            foreach (var it in doc.Items)
                Items.Add(new DocItemEditViewModel
                {
                    Id = it.Id,
                    Category = it.Category,
                    Description = it.Description,
                    Qty = it.Qty,
                    Rate = it.Rate
                });

            foreach (var p in doc.Payments.OrderBy(p => p.Date))
                Payments.Add(new PaymentEditViewModel
                {
                    Id = p.Id,
                    Date = p.Date,
                    Method = p.Method,
                    Reference = p.Reference,
                    Amount = p.Amount,
                    Notes = p.Notes
                });

            foreach (var a in doc.Attachments.OrderBy(a => a.AddedAt))
                Attachments.Add(new AttachmentViewModel
                {
                    Id = a.Id,
                    FileName = a.FileName,
                    RelativePath = a.RelativePath,
                    AddedAt = a.AddedAt
                });
        }
        else
        {
            Number = DocNumbers.Next(db.UsedNumbers(type));
            if (presetClientId is int pc) SelectedClient = Clients.FirstOrDefault(c => c.Id == pc);
            var co = db.Companies.Find(1);
            Notes = $"Thank you for choosing {(string.IsNullOrWhiteSpace(co?.Name) ? "Handy Force LLC" : co!.Name)}.";
        }

        AddItemCommand = new RelayCommand(() => Items.Add(new DocItemEditViewModel { Qty = 1 }));

        foreach (var pl in db.PriceListItems.ToList().OrderBy(p => p.Description))
            PriceList.Add(pl);
        AddFromPriceListCommand = new RelayCommand(() =>
        {
            if (SelectedPriceItem == null) return;
            Items.Add(new DocItemEditViewModel
            {
                Category = SelectedPriceItem.Category,
                Description = SelectedPriceItem.Description,
                Qty = 1,
                Rate = SelectedPriceItem.Rate
            });
            RecalcTotal();
        }, () => SelectedPriceItem != null);
        RemoveItemCommand = new RelayCommand(
            () => { if (SelectedItem != null) Items.Remove(SelectedItem); },
            () => SelectedItem != null);

        Items.CollectionChanged += (_, _) => OnPropertyChanged(nameof(Total));

        AddUnbilledExpensesCommand = new RelayCommand(AddUnbilledExpenses, () => Type == DocType.Invoice && SelectedClient != null);

        AddPaymentCommand = new RelayCommand(() => Payments.Add(new PaymentEditViewModel { Date = DateTime.Today }));
        RemovePaymentCommand = new RelayCommand(
            () => { if (SelectedPayment != null) Payments.Remove(SelectedPayment); },
            () => SelectedPayment != null);

        // Editing an amount in the payments grid must update Paid / Balance too, not just add/remove.
        void PaymentsChanged()
        {
            _paymentsTouched = true;
            OnPropertyChanged(nameof(AmountPaid));
            OnPropertyChanged(nameof(Balance));
            RaiseLockAndCredit();
        }
        foreach (var p in Payments) p.PropertyChanged += (_, _) => PaymentsChanged();
        Payments.CollectionChanged += (_, e) =>
        {
            if (e.NewItems != null) foreach (PaymentEditViewModel p in e.NewItems) p.PropertyChanged += (_, _) => PaymentsChanged();
            PaymentsChanged();
        };

        if (type == DocType.Invoice)
        {
            _lockedAtLoad = id != null && FullyPaid;
            try { _clientCreditBase = CreditService.Available(_selectedClient?.Id, CustomerName, id); } catch { }
        }
        ApplyCreditCommand = new RelayCommand(() =>
        {
            var amt = Math.Min(ClientCredit, Balance);
            if (amt <= 0) return;
            Payments.Add(new PaymentEditViewModel { Date = DateTime.Today, Method = CreditService.Method, Amount = amt, Notes = "Credit from an earlier overpayment" });
        });
        _paymentsTouched = false;

        AddAttachmentCommand = new RelayCommand(AddAttachment, () => IsSaved);
        RemoveAttachmentCommand = new RelayCommand(RemoveAttachment, () => SelectedAttachment != null);
        OpenAttachmentCommand = new RelayCommand(OpenAttachment, () => SelectedAttachment != null);

        CaptureSignatureCommand = new RelayCommand(CaptureSignature, () => IsSaved);
        ClearSignatureCommand = new RelayCommand(ClearSignature, () => IsSaved && HasSignature);

        PrintCommand = new RelayCommand(PrintPdf, () => IsSaved);
        SavePdfAndEmailCommand = new RelayCommand(SavePdfAndEmail, () => IsSaved);
        ConvertToInvoiceCommand = new RelayCommand(() => Convert("invoice"), () => IsSaved && Type == DocType.Estimate);
        ConvertToWorkOrderCommand = new RelayCommand(() => Convert("workorder"), () => IsSaved && Type == DocType.Estimate);
        TimeEstimateCommand = new RelayCommand(OpenTimeEstimate, () => Type == DocType.Estimate);
        ConvertToProjectCommand = new RelayCommand(() => Convert("project"), () => IsSaved && Type == DocType.Estimate);
        RepeatMonthlyCommand = new RelayCommand(() =>
        {
            IsRecurring = true;
            RecurrenceFrequency = "Monthly";
            NextRunDate = Date.AddMonths(1);
            MessageBox.Show($"This invoice will repeat monthly. The next draft is created on {NextRunDate:MM/dd/yyyy}. Click Save to keep it.",
                "Repeat monthly", MessageBoxButton.OK, MessageBoxImage.Information);
        }, () => Type == DocType.Invoice);
        foreach (var it in Items) it.PropertyChanged += (_, _) => RecalcTotal();
        Items.CollectionChanged += (_, e) =>
        {
            if (e.NewItems != null) foreach (DocItemEditViewModel it in e.NewItems) it.PropertyChanged += (_, _) => RecalcTotal();
            RecalcTotal();
        };
    }

    private void OpenTimeEstimate()
    {
        if (!Save()) return;
        if (_id is not int docId) return;
        int teId;
        using (var db = new AppDbContext())
        {
            var te = db.TimeEstimates.FirstOrDefault(t => t.DocumentId == docId);
            if (te == null)
            {
                var co = db.Companies.Find(1);
                te = new TimeEstimate
                {
                    Name = string.IsNullOrWhiteSpace(Job) ? $"Estimate EST:{Number}" : $"Estimate EST:{Number} – {Job.Trim()}",
                    Date = DateTime.Today, DocumentId = docId, ClientId = SelectedClient?.Id, ProjectId = SelectedProject?.Id,
                    LaborRatePerHour = co?.LaborRate1 ?? 85, AdditionalLaborRatePerHour = co?.LaborRate2 ?? 50, CrewSize = 1,
                    Notes = $"Time & parts estimate for Estimate EST:{Number}",
                };
                db.TimeEstimates.Add(te);
                db.SaveChanges();
            }
            teId = te.Id;
        }
        new TimeEstimateEditWindow(teId) { Owner = Application.Current.MainWindow }.ShowDialog();
    }

    /// <summary>Old app's woFromEstimate: labor/service lines become the checklist, material lines the materials list.</summary>
    private static WorkOrder WorkOrderFromEstimate(AppDbContext db, Document est)
    {
        var work = est.Items.Where(i => i.Category != "Material" && !string.IsNullOrWhiteSpace(i.Description)).ToList();
        var mats = est.Items.Where(i => i.Category == "Material" && !string.IsNullOrWhiteSpace(i.Description)).ToList();
        var wo = new WorkOrder
        {
            Number = DocNumbers.Next(db.UsedNumbers("WorkOrder")),
            Date = DateTime.Today, ClientId = est.ClientId, ProjectId = est.ProjectId,
            Job = est.Job,
            Description = $"Work per Estimate EST:{est.Number}.",
            Materials = string.Join(Environment.NewLine, mats.Select(i => $"{i.Qty:0.##} × {i.Description}")),
            Notes = $"From estimate EST:{est.Number}",
            SourceEstimateId = est.Id,
        };
        int n = 0;
        foreach (var i in work) wo.Tasks.Add(new WorkOrderTask { Text = i.Description, Done = false, SortOrder = n++ });
        db.WorkOrders.Add(wo);
        db.SaveChanges();
        return wo;
    }

    /// <summary>Estimate → invoice / work order / project (the old app's Convert buttons).</summary>
    private void Convert(string target)
    {
        if (_id is not int estId) return;
        if (!Save()) return;
        using var db = new AppDbContext();
        var est = db.Documents.Include(d => d.Items).First(d => d.Id == estId);
        string message;
        switch (target)
        {
            case "invoice":
            {
                var inv = new Document
                {
                    Type = DocType.Invoice,
                    Number = DocNumbers.Next(db.UsedNumbers(DocType.Invoice)),
                    Date = DateTime.Today,
                    ClientId = est.ClientId, CustomerName = est.CustomerName, CustomerCompany = est.CustomerCompany,
                    CustomerContact = est.CustomerContact, CustomerAddress = est.CustomerAddress, CustomerPhone = est.CustomerPhone,
                    CustomerEmail = est.CustomerEmail, Job = est.Job, Notes = est.Notes, ProjectId = est.ProjectId,
                    TaxOption = est.TaxOption, TaxRate = est.TaxRate, SourceEstimateId = est.Id,
                };
                foreach (var it in est.Items) inv.Items.Add(new DocItem { Category = it.Category, Description = it.Description, Qty = it.Qty, Rate = it.Rate });
                db.Documents.Add(inv);
                est.Status = "Converted";
                db.SaveChanges();
                message = $"Invoice {inv.Number} was created from this estimate.";
                Status = "Converted";
                new DocumentEditWindow(DocType.Invoice, inv.Id) { Owner = Application.Current.MainWindow }.ShowDialog();
                break;
            }
            case "workorder":
            {
                // Like the old app: an estimate that already has a work order opens it instead of making another.
                var existingWo = db.WorkOrders.FirstOrDefault(w => w.SourceEstimateId == est.Id);
                if (existingWo != null)
                {
                    new WorkOrderEditWindow(existingWo.Id, null) { Owner = Application.Current.MainWindow }.ShowDialog();
                    return;
                }
                WorkOrder wo;
                using (var tx = db.Database.BeginTransaction())   // work order + estimate status together
                {
                    wo = WorkOrderFromEstimate(db, est);
                    est.Status = "Converted";
                    db.SaveChanges();
                    tx.Commit();
                }
                Status = "Converted";
                message = $"Work order WO:{wo.Number} was created from this estimate.";
                new WorkOrderEditWindow(wo.Id, null) { Owner = Application.Current.MainWindow }.ShowDialog();
                break;
            }
            default:
            {
                if (est.ProjectId is int linked && db.Projects.Any(p => p.Id == linked))
                {
                    new ProjectEditWindow(linked) { Owner = Application.Current.MainWindow }.ShowDialog();
                    return;
                }
                var custName = string.IsNullOrWhiteSpace(est.CustomerName) ? "Project" : est.CustomerName.Trim();
                var pr = new Project
                {
                    Number = DocNumbers.Next(db.UsedNumbers("Project")),
                    Name = string.IsNullOrWhiteSpace(est.Job) ? custName : $"{custName} – {est.Job.Trim()}",
                    Location = est.Job.Trim(),
                    ClientId = est.ClientId, StartDate = DateTime.Today, Status = "Planning",
                    // Old app: the contract value is the estimate's subtotal (before tax).
                    ContractValue = Math.Round(est.Subtotal, 2), Notes = $"Converted from Estimate EST:{est.Number}",
                    SheetContingency = 0, SheetMarkup = 0,
                };
                int order = 0;
                foreach (var it in est.Items.Where(i => !string.IsNullOrWhiteSpace(i.Description)))
                    pr.SheetLines.Add(new ProjectSheetLine
                    {
                        SortOrder = order++,
                        Category = it.Category == "Material" ? "Materials" : it.Category == "Labor / Service" ? "Labor" : "Other",
                        Description = it.Description, Qty = it.Qty, Unit = "ea", UnitCost = 0,
                    });
                using (var tx = db.Database.BeginTransaction())   // project + links + estimate status together
                {
                    db.Projects.Add(pr);
                    db.SaveChanges();
                    est.ProjectId = pr.Id;
                    est.Status = "Converted";
                    // Work orders made from this estimate move to the new project too.
                    foreach (var w in db.WorkOrders.Where(w => w.SourceEstimateId == est.Id && w.ProjectId == null)) w.ProjectId = pr.Id;
                    db.SaveChanges();
                    tx.Commit();
                }
                Status = "Converted";
                _selectedProject = null;
                Projects.Add(pr);
                SelectedProject = pr;
                message = $"Project \"{pr.Name}\" was created from this estimate and linked to it.";
                new ProjectEditWindow(pr.Id) { Owner = Application.Current.MainWindow }.ShowDialog();
                break;
            }
        }
        Converted?.Invoke(message);
    }

    public void RecalcTotal()
    {
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(Tax));
        OnPropertyChanged(nameof(TaxLine));
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(DepositAmount));
        OnPropertyChanged(nameof(Balance));
        RaiseLockAndCredit();
    }

    private void AddUnbilledExpenses()
    {
        if (SelectedClient == null) return;

        var picker = new ExpensePickerWindow(SelectedClient.Id) { Owner = Application.Current.MainWindow };
        if (picker.ShowDialog() != true) return;

        using var db = new AppDbContext();
        foreach (var picked in picker.SelectedExpenses)
        {
            // Same rule as "Assign to invoice" on the expense: cost + 20% unless markup is off.
            var exp = db.Expenses.Find(picked.Id);
            var price = exp?.PriceToBill ?? picked.Amount;
            Items.Add(new DocItemEditViewModel
            {
                Category = string.IsNullOrWhiteSpace(exp?.Category) ? "Expense" : exp!.Category,
                Description = string.IsNullOrWhiteSpace(picked.Description) ? "Expense" : picked.Description,
                Qty = 1,
                Rate = price
            });
            _pendingBilledExpenseIds.Add(picked.Id);
        }
    }

    private readonly System.Collections.Generic.Dictionary<PaymentEditViewModel, Payment> newPayments = new();

    private void RaiseLockAndCredit()
    {
        foreach (var n in new[] { nameof(IsLocked), nameof(IsEditable), nameof(Overpaid), nameof(IsOverpaid), nameof(OverpaidText),
                     nameof(ClientCredit), nameof(CanApplyCredit), nameof(ClientCreditText) })
            OnPropertyChanged(n);
    }

    public bool Save()
    {
        using var db = new AppDbContext();
        Document entity = _id is int id
            ? db.Documents.Include(d => d.Items).Include(d => d.Payments).First(d => d.Id == id)
            : new Document { Type = Type, Number = Number = NumberGuard.Free(Number,
                db.UsedNumbers(Type), Type == DocType.Invoice ? "Invoice" : "Estimate") };
        if (!VersionOk(db, entity, "document")) return false;

        if (Type == DocType.Invoice && IsOverpaid && _paymentsTouched &&
            MessageBox.Show($"The payments are {Overpaid:C} more than this invoice's total.\n\n" +
                            "Keep the extra as a credit for this client? It can be applied to their other invoices.\n\n" +
                            "Yes: save and keep the credit.  No: go back and fix the payment.",
                            "Overpayment", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return false;

        var locked = IsLocked;
        if (!locked) {
        entity.Date = Date;
        entity.Due = Due;

        // Like the old app: saving a document for a new customer adds them to Clients.
        if (SelectedClient == null && !string.IsNullOrWhiteSpace(CustomerName))
        {
            var nm = CustomerName.Trim().ToLowerInvariant();
            var existing = db.Clients.ToList().FirstOrDefault(c => c.Name.Trim().ToLowerInvariant() == nm || c.Company.Trim().ToLowerInvariant() == nm);
            if (existing == null)
            {
                existing = new Client
                {
                    Company = string.IsNullOrWhiteSpace(CustomerCompany) ? CustomerName.Trim() : CustomerCompany.Trim(),
                    DisplayName = string.IsNullOrWhiteSpace(CustomerCompany) || CustomerCompany.Trim() == CustomerName.Trim() ? "" : CustomerName.Trim(),
                    Contact = CustomerContact.Trim(), Address = CustomerAddress.Trim(), Phone = CustomerPhone.Trim(), Email = CustomerEmail.Trim(),
                };
                db.Clients.Add(existing);
                db.SaveChanges();
            }
            _selectedClient = existing;
            if (!Clients.Any(c => c.Id == existing.Id)) Clients.Add(existing);
            OnPropertyChanged(nameof(SelectedClient));
        }
        entity.ClientId = SelectedClient?.Id;
        entity.CustomerName = CustomerName.Trim();
        entity.CustomerAddress = CustomerAddress.Trim();
        entity.CustomerPhone = CustomerPhone.Trim();
        entity.CustomerEmail = CustomerEmail.Trim();
        entity.Job = Job.Trim();
        entity.Notes = Notes.Trim();
        entity.Status = Status;
        entity.CustomerCompany = CustomerCompany.Trim();
        entity.CustomerContact = CustomerContact.Trim();
        entity.ProjectId = SelectedProject?.Id;
        entity.WorkOrderId = Type == DocType.Invoice ? SelectedWorkOrder?.Id : null;
        entity.SourceEstimateId = _sourceEstimateId;
        entity.TaxOption = TaxOption;
        entity.TaxRate = TaxRate;
        entity.DepositPct = Type == DocType.Estimate ? DepositPct : 0;

        if (Type == DocType.Invoice)
        {
            entity.IsRecurring = IsRecurring;
            entity.RecurrenceFrequency = RecurrenceFrequency;
            entity.NextRunDate = IsRecurring ? NextRunDate : null;
        }

        // Replace line items wholesale -- simplest correct approach for a small per-doc item list.
        entity.Items.Clear();
        foreach (var it in Items)
            entity.Items.Add(new DocItem
            {
                Category = it.Category.Trim(),
                Description = it.Description.Trim(),
                Qty = it.Qty,
                Rate = it.Rate
            });

        } // end of fields a locked (paid) invoice keeps

        if (Type == DocType.Invoice)
        {
            // Update payments in place (matched by Id) so saving an invoice doesn't delete and
            // re-add every payment -- which also filled the activity log with false entries.
            var keep = Payments.Where(p => p.Id != 0).Select(p => p.Id).ToHashSet();
            newPayments.Clear();
            foreach (var gone in entity.Payments.Where(p => !keep.Contains(p.Id)).ToList())
                entity.Payments.Remove(gone);
            foreach (var p in Payments)
            {
                var row = p.Id != 0 ? entity.Payments.FirstOrDefault(x => x.Id == p.Id) : null;
                if (row == null) { row = new Payment(); entity.Payments.Add(row); newPayments[p] = row; }
                row.Date = p.Date;
                row.Method = p.Method;
                row.Reference = p.Reference.Trim();
                row.Amount = p.Amount;
                row.Notes = p.Notes.Trim();
            }
        }

        // Fully paid by its payments: marked Paid (and locked from now on).
        if (Type == DocType.Invoice && FullyPaid && entity.Status != "Paid") { entity.Status = "Paid"; Status = "Paid"; }

        bool wasNew = _id == null;
        if (wasNew) db.Documents.Add(entity);
        db.SaveChanges();

        if (wasNew) _id = entity.Id;
        if (Type == DocType.Invoice)
        {
            _lockedAtLoad = FullyPaid;
            _paymentsTouched = false;
            try { _clientCreditBase = CreditService.Available(SelectedClient?.Id, CustomerName, _id); } catch { }
            RaiseLockAndCredit();
        }

        // Old app: saving an estimate as Approved creates its work order automatically (once).
        if (Type == DocType.Estimate && Status == "Approved" && !db.WorkOrders.Any(w => w.SourceEstimateId == entity.Id))
        {
            var wo = WorkOrderFromEstimate(db, entity);
            MessageBox.Show($"Estimate approved: work order WO:{wo.Number} was created for it.", "Work order created",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // New payment rows now have Ids; remember them so the next save updates instead of re-adding.
        foreach (var (vm, row) in newPayments) vm.Id = row.Id;

        if (_pendingBilledExpenseIds.Count > 0)
        {
            foreach (var expId in _pendingBilledExpenseIds)
            {
                var exp = db.Expenses.Find(expId);
                if (exp == null) continue;
                exp.IsBilled = true;
                exp.DocumentId = entity.Id;
                exp.BilledPrice = exp.PriceToBill;
            }
            db.SaveChanges();
            _pendingBilledExpenseIds.Clear();
        }

        // Refresh command CanExecute now that the document has an Id.
        AddAttachmentCommand.RaiseCanExecuteChanged();
        CaptureSignatureCommand.RaiseCanExecuteChanged();
        ClearSignatureCommand.RaiseCanExecuteChanged();
        PrintCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
        VersionSaved(entity);
        return true;
    }

    private void AddAttachment()
    {
        if (_id is not int docId) return;

        var dlg = new OpenFileDialog
        {
            Filter = "PDF and drawing files (*.pdf;*.dwg;*.dxf)|*.pdf;*.dwg;*.dxf|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;

        var relPath = AttachmentFileService.CopyIntoStorage(docId, dlg.FileName);

        using var db = new AppDbContext();
        var attachment = new Attachment
        {
            DocumentId = docId,
            FileName = Path.GetFileName(dlg.FileName),
            RelativePath = relPath,
            AddedAt = DateTime.Now
        };
        db.Attachments.Add(attachment);
        db.SaveChanges();

        Attachments.Add(new AttachmentViewModel
        {
            Id = attachment.Id,
            FileName = attachment.FileName,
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
        var entity = db.Attachments.Find(SelectedAttachment.Id);
        if (entity != null)
        {
            AttachmentFileService.Delete(entity.RelativePath);
            db.Attachments.Remove(entity);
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
        Process.Start(new ProcessStartInfo(full) { UseShellExecute = true });
    }

    private void CaptureSignature()
    {
        if (_id is not int docId) return;

        var win = new SignatureWindow(string.IsNullOrWhiteSpace(SignedByName) ? CustomerName : SignedByName)
        {
            Owner = Application.Current.MainWindow
        };
        if (win.ShowDialog() != true) return;

        using var db = new AppDbContext();
        var entity = db.Documents.Find(docId);
        if (entity == null) return;

        entity.SignatureImage = win.SignatureImage;
        entity.SignedByName = win.SignedByName;
        entity.SignedAt = DateTime.Now;
        db.SaveChanges();

        SignatureImage = entity.SignatureImage;
        SignedByName = entity.SignedByName;
        SignedAt = entity.SignedAt;
        ClearSignatureCommand.RaiseCanExecuteChanged();
    }

    private void ClearSignature()
    {
        if (_id is not int docId) return;

        using var db = new AppDbContext();
        var entity = db.Documents.Find(docId);
        if (entity == null) return;

        entity.SignatureImage = null;
        entity.SignedByName = "";
        entity.SignedAt = null;
        db.SaveChanges();

        SignatureImage = null;
        SignedByName = "";
        SignedAt = null;
        ClearSignatureCommand.RaiseCanExecuteChanged();
    }

    private void SavePdfAndEmail()
    {
        if (_id is not int docId) return;
        if (!Save()) return;
        using var db = new AppDbContext();
        var doc = db.Documents.Include(d => d.Items).Include(d => d.Payments).First(d => d.Id == docId);
        var company = db.Companies.Find(1) ?? new Company();
        try
        {
            var path = DocumentPdfBuilder.Generate(doc, company);
            // Show the PDF in its folder so it can be dragged into the email, then open the email.
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            var subject = $"{company.Name} {HandyPaperForces.Data.DocNumbers.Title(doc.Type, doc.Number)}";
            var body = $"Hello {doc.CustomerName},\n\nAttached is {HandyPaperForces.Data.DocNumbers.Title(doc.Type, doc.Number)} for {doc.Total:C}" +
                       (doc.Type == DocType.Invoice ? $" (balance due {doc.Balance:C})" : "") +
                       $".\n\nThank you,\n{company.Name}\n{company.Phone}";
            var mailto = $"mailto:{Uri.EscapeDataString(doc.CustomerEmail ?? "")}?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(body)}";
            Process.Start(new ProcessStartInfo(mailto) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not create the PDF or open your email: {ex.Message}", "Save PDF & email",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void PrintPdf()
    {
        if (_id is not int docId) return;

        using var db = new AppDbContext();
        var doc = db.Documents
            .Include(d => d.Items)
            .Include(d => d.Payments)
            .First(d => d.Id == docId);

        var company = db.Companies.Find(1) ?? new Company();

        try
        {
            var path = DocumentPdfBuilder.Generate(doc, company);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not generate the PDF: {ex.Message}", "Print / PDF export",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
