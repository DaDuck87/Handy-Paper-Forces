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

    public int Number { get; }

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    private DateTime? _due;
    public DateTime? Due { get => _due; set => Set(ref _due, value); }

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
                CustomerName = value.Company;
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

    private string _job = "";
    public string Job { get => _job; set => Set(ref _job, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    public string[] StatusOptions { get; }

    private string _status;
    public string Status { get => _status; set => Set(ref _status, value); }

    public ObservableCollection<DocItemEditViewModel> Items { get; } = new();

    public decimal Total => Items.Sum(i => i.Amount);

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
    public decimal Balance => Total - AmountPaid;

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
    public bool IsRecurring { get => _isRecurring; set => Set(ref _isRecurring, value); }

    public string[] RecurrenceFrequencyOptions { get; } = { "Weekly", "Monthly", "Quarterly", "Yearly" };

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

    public DocumentEditViewModel(DocType type, int? id)
    {
        Type = type;
        _id = id;
        StatusOptions = type == DocType.Invoice
            ? new[] { "Draft", "Sent", "Paid" }
            : new[] { "Draft", "Sent", "Accepted" };
        _status = StatusOptions[0];

        using var db = new AppDbContext();
        foreach (var c in db.Clients.OrderBy(c => c.Company))
            Clients.Add(c);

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
            var max = db.Documents.Where(d => d.Type == type).Select(d => (int?)d.Number).Max() ?? (type == DocType.Invoice ? 1000 : 2000);
            Number = max + 1;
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

        Payments.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(AmountPaid));
            OnPropertyChanged(nameof(Balance));
        };

        AddAttachmentCommand = new RelayCommand(AddAttachment, () => IsSaved);
        RemoveAttachmentCommand = new RelayCommand(RemoveAttachment, () => SelectedAttachment != null);
        OpenAttachmentCommand = new RelayCommand(OpenAttachment, () => SelectedAttachment != null);

        CaptureSignatureCommand = new RelayCommand(CaptureSignature, () => IsSaved);
        ClearSignatureCommand = new RelayCommand(ClearSignature, () => IsSaved && HasSignature);

        PrintCommand = new RelayCommand(PrintPdf, () => IsSaved);
    }

    public void RecalcTotal()
    {
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(Balance));
    }

    private void AddUnbilledExpenses()
    {
        if (SelectedClient == null) return;

        var picker = new ExpensePickerWindow(SelectedClient.Id) { Owner = Application.Current.MainWindow };
        if (picker.ShowDialog() != true) return;

        foreach (var picked in picker.SelectedExpenses)
        {
            Items.Add(new DocItemEditViewModel
            {
                Category = "Expense",
                Description = picked.Description,
                Qty = 1,
                Rate = picked.Amount
            });
            _pendingBilledExpenseIds.Add(picked.Id);
        }
    }

    public void Save()
    {
        using var db = new AppDbContext();
        Document entity = _id is int id
            ? db.Documents.Include(d => d.Items).Include(d => d.Payments).First(d => d.Id == id)
            : new Document { Type = Type, Number = Number };

        entity.Date = Date;
        entity.Due = Due;
        entity.ClientId = SelectedClient?.Id;
        entity.CustomerName = CustomerName.Trim();
        entity.CustomerAddress = CustomerAddress.Trim();
        entity.CustomerPhone = CustomerPhone.Trim();
        entity.CustomerEmail = CustomerEmail.Trim();
        entity.Job = Job.Trim();
        entity.Notes = Notes.Trim();
        entity.Status = Status;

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

        if (Type == DocType.Invoice)
        {
            entity.Payments.Clear();
            foreach (var p in Payments)
                entity.Payments.Add(new Payment
                {
                    Date = p.Date,
                    Method = p.Method,
                    Reference = p.Reference.Trim(),
                    Amount = p.Amount,
                    Notes = p.Notes.Trim()
                });
        }

        bool wasNew = _id == null;
        if (wasNew) db.Documents.Add(entity);
        db.SaveChanges();

        if (wasNew) _id = entity.Id;

        if (_pendingBilledExpenseIds.Count > 0)
        {
            foreach (var expId in _pendingBilledExpenseIds)
            {
                var exp = db.Expenses.Find(expId);
                if (exp == null) continue;
                exp.IsBilled = true;
                exp.DocumentId = entity.Id;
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
