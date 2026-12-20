using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using Microsoft.Win32;
using Microsoft.EntityFrameworkCore;
using System.Windows;

namespace HandyPaperForces.ViewModels;

public class ExpenseEditViewModel : ViewModelBase
{
    private int _id;
    public bool IsSaved => _id != 0;

    // Categories and payment methods from the original app.
    public static readonly string[] Categories =
    {
        "Materials", "Tools & Equipment", "Fuel & Vehicle", "Vehicle Repairs", "Subcontractors", "Permits",
        "Dump / Disposal Fees", "Office Supplies", "Phone & Internet", "Insurance", "Advertising",
        "Software & Subscriptions", "Professional Services", "Meals", "Other",
    };
    public static readonly string[] Methods =
        { "Cash", "Check", "Credit / Debit Card", "Zelle", "Venmo", "PayPal", "Bank Transfer / ACH", "Other" };
    public ObservableCollection<string> CategoryOptions { get; } = new(Categories);
    public ObservableCollection<string> PaymentMethodOptions { get; } = new(Methods);

    private string _reference = "";
    public string Reference { get => _reference; set => Set(ref _reference, value); }
    public ObservableCollection<Project?> Projects { get; } = new();
    private Project? _selectedProject;
    public Project? SelectedProject { get => _selectedProject; set => Set(ref _selectedProject, value); }

    // "Assign to invoice": saving adds a line to that invoice at cost (+20% markup if checked).
    public ObservableCollection<Document?> Invoices { get; } = new();
    private Document? _assignInvoice;
    public Document? AssignInvoice
    {
        get => _assignInvoice;
        set { if (Set(ref _assignInvoice, value)) { OnPropertyChanged(nameof(ShowBillingOptions)); OnPropertyChanged(nameof(BillingPreview)); } }
    }
    private bool _markup = true;
    public bool Markup { get => _markup; set { if (Set(ref _markup, value)) OnPropertyChanged(nameof(BillingPreview)); } }
    private bool _attachReceiptToInvoice;
    public bool AttachReceiptToInvoice { get => _attachReceiptToInvoice; set => Set(ref _attachReceiptToInvoice, value); }
    public bool ShowBillingOptions => AssignInvoice != null && !IsBilled;
    public bool CanChangeInvoice => !IsBilled;
    public string BillingPreview => AssignInvoice == null || IsBilled ? "" :
        $"Saving adds a line to invoice {AssignInvoice.Number}: {Category} - {(string.IsNullOrWhiteSpace(Description) ? "Expense" : Description)} - " +
        $"{Math.Round(Amount * (Markup ? 1.2m : 1m), 2):C}. The vendor{(Markup ? ", original cost and markup" : " and cost")} stay private.";

    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }

    public ObservableCollection<Vendor> Vendors { get; } = new();

    private Vendor? _selectedVendor;
    public Vendor? SelectedVendor
    {
        get => _selectedVendor;
        set
        {
            if (Set(ref _selectedVendor, value) && value != null)
                VendorName = value.Name;
        }
    }

    private string _vendorName = "";
    public string VendorName { get => _vendorName; set => Set(ref _vendorName, value); }

    private string _category = "Materials";
    public string Category { get => _category; set => Set(ref _category, value); }

    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }

    private decimal _amount;
    public decimal Amount { get => _amount; set { if (Set(ref _amount, value)) OnPropertyChanged(nameof(BillingPreview)); } }

    private string _paymentMethod = "";
    public string PaymentMethod { get => _paymentMethod; set => Set(ref _paymentMethod, value); }

    private bool _billable;
    public bool Billable { get => _billable; set => Set(ref _billable, value); }

    public ObservableCollection<Client> Clients { get; } = new();

    private Client? _selectedClient;
    public Client? SelectedClient { get => _selectedClient; set => Set(ref _selectedClient, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    // ---- Billing status (read-only; set by the Invoice editor's "Add unbilled expenses" action) ----
    public bool IsBilled { get; private set; }
    public int? BilledInvoiceNumber { get; private set; }
    public string BilledStatusText => IsBilled
        ? $"Billed on Invoice {BilledInvoiceNumber}. Editing it won't add a second line."
        : (Billable ? "Billable - not yet invoiced" : "Not billable");

    // ---- Receipt photo ----
    private string _receiptFilePath = "";
    public string ReceiptFilePath { get => _receiptFilePath; set { Set(ref _receiptFilePath, value); OnPropertyChanged(nameof(HasReceipt)); } }
    public bool HasReceipt => !string.IsNullOrWhiteSpace(ReceiptFilePath);

    public RelayCommand AttachReceiptCommand { get; }
    public RelayCommand ViewReceiptCommand { get; }
    public RelayCommand ClearReceiptCommand { get; }

    public ExpenseEditViewModel(Expense expense)
    {
        _id = expense.Id;
        RememberVersion<Expense>(_id);

        using var db = new AppDbContext();
        foreach (var v in db.Vendors.OrderBy(v => v.Name))
            Vendors.Add(v);
        foreach (var c in db.Clients.OrderBy(c => c.Company))
            Clients.Add(c);
        Projects.Add(null);
        foreach (var p in db.Projects.OrderBy(p => p.Name).ToList()) Projects.Add(p);
        Invoices.Add(null);
        foreach (var d in db.Documents.Where(d => d.Type == DocType.Invoice).OrderByDescending(d => d.Number).ToList()) Invoices.Add(d);

        Date = expense.Date;
        if (expense.VendorId is int vid) _selectedVendor = Vendors.FirstOrDefault(v => v.Id == vid);
        VendorName = expense.VendorName;
        Category = string.IsNullOrWhiteSpace(expense.Category) ? "Materials" : expense.Category;
        if (!CategoryOptions.Contains(Category)) CategoryOptions.Add(Category);
        Description = expense.Description;
        Amount = expense.Amount;
        PaymentMethod = expense.PaymentMethod ?? "";
        if (PaymentMethod != "" && !PaymentMethodOptions.Contains(PaymentMethod)) PaymentMethodOptions.Add(PaymentMethod);
        Reference = expense.Reference;
        _selectedProject = Projects.FirstOrDefault(p => p != null && p.Id == expense.ProjectId);
        _markup = expense.Markup;
        _attachReceiptToInvoice = expense.AttachReceiptToInvoice;
        Billable = expense.Billable;
        if (expense.ClientId is int cid) _selectedClient = Clients.FirstOrDefault(c => c.Id == cid);
        Notes = expense.Notes;
        ReceiptFilePath = expense.ReceiptFilePath;
        IsBilled = expense.IsBilled;

        if (expense.DocumentId is int docId)
        {
            var doc = db.Documents.Find(docId);
            BilledInvoiceNumber = doc?.Number;
            _assignInvoice = Invoices.FirstOrDefault(d => d != null && d.Id == docId);
        }

        AttachReceiptCommand = new RelayCommand(AttachReceipt, () => IsSaved);
        ViewReceiptCommand = new RelayCommand(ViewReceipt, () => HasReceipt);
        ClearReceiptCommand = new RelayCommand(ClearReceipt, () => HasReceipt);
    }

    public bool Save()
    {
        using var db = new AppDbContext();
        Expense entity = _id == 0 ? new Expense() : db.Expenses.Find(_id) ?? new Expense();
        if (!VersionOk(db, entity, "expense")) return false;

        entity.Date = Date;
        entity.VendorId = SelectedVendor?.Id;
        entity.VendorName = VendorName.Trim();
        entity.Category = Category;
        entity.Description = Description.Trim();
        entity.Amount = Amount;
        entity.PaymentMethod = PaymentMethod;
        entity.Billable = Billable;
        entity.ClientId = Billable ? SelectedClient?.Id : null;
        entity.Notes = Notes.Trim();
        entity.Reference = Reference.Trim();
        entity.ProjectId = SelectedProject?.Id;
        entity.Markup = Markup;
        entity.AttachReceiptToInvoice = AttachReceiptToInvoice;

        bool wasNew = _id == 0;
        if (wasNew) db.Expenses.Add(entity);
        db.SaveChanges(); VersionSaved(entity);
        if (wasNew) _id = entity.Id;

        // Assign to invoice: add one line showing only category, description and final price.
        if (AssignInvoice != null && !entity.IsBilled)
        {
            var inv = db.Documents.Include(d => d.Items).Include(d => d.Payments).FirstOrDefault(d => d.Id == AssignInvoice.Id);
            if (inv != null && inv.Payments.Count > 0 && inv.Total > 0 && inv.AmountPaid >= inv.Total - 0.005m)
            {
                MessageBox.Show($"Invoice {inv.Number} is paid, so it's locked and the expense wasn't added to it. Pick an unpaid invoice.",
                    "Invoice is paid", MessageBoxButton.OK, MessageBoxImage.Information);
                inv = null;
            }
            if (inv != null)
            {
                var price = entity.PriceToBill;
                inv.Items.Add(new DocItem { Category = string.IsNullOrWhiteSpace(entity.Category) ? "Expense" : entity.Category,
                    Description = string.IsNullOrWhiteSpace(entity.Description) ? "Expense" : entity.Description, Qty = 1, Rate = price });
                entity.IsBilled = true;
                entity.Billable = true;
                entity.ClientId ??= inv.ClientId;
                entity.DocumentId = inv.Id;
                entity.BilledPrice = price;
                db.SaveChanges();
                IsBilled = true;
                BilledInvoiceNumber = inv.Number;
                OnPropertyChanged(nameof(ShowBillingOptions));
                OnPropertyChanged(nameof(CanChangeInvoice));
                OnPropertyChanged(nameof(BillingPreview));
                MessageBox.Show($"Added to invoice {inv.Number} at {price:C}.", "Expense billed", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        else if (entity.IsBilled)
        {
            db.SaveChanges();
        }

        AttachReceiptCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
        OnPropertyChanged(nameof(BilledStatusText));
        VersionSaved(entity);
        return true;
    }

    private void AttachReceipt()
    {
        if (!IsSaved) return;

        var dlg = new OpenFileDialog
        {
            Filter = "Images and PDFs (*.jpg;*.jpeg;*.png;*.pdf)|*.jpg;*.jpeg;*.png;*.pdf|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog() != true) return;

        if (HasReceipt) AttachmentFileService.Delete(ReceiptFilePath);

        var relPath = AttachmentFileService.CopyIntoStorage("expenses", _id, dlg.FileName);

        using var db = new AppDbContext();
        var entity = db.Expenses.Find(_id);
        if (entity != null)
        {
            entity.ReceiptFilePath = relPath;
            db.SaveChanges();
        }

        ReceiptFilePath = relPath;
        ViewReceiptCommand.RaiseCanExecuteChanged();
        ClearReceiptCommand.RaiseCanExecuteChanged();
    }

    private void ViewReceipt()
    {
        if (!HasReceipt) return;
        var full = AttachmentFileService.FullPath(ReceiptFilePath);
        if (!File.Exists(full)) return;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(full) { UseShellExecute = true });
    }

    private void ClearReceipt()
    {
        if (!HasReceipt) return;
        AttachmentFileService.Delete(ReceiptFilePath);

        using var db = new AppDbContext();
        var entity = db.Expenses.Find(_id);
        if (entity != null)
        {
            entity.ReceiptFilePath = "";
            db.SaveChanges();
        }

        ReceiptFilePath = "";
        ViewReceiptCommand.RaiseCanExecuteChanged();
        ClearReceiptCommand.RaiseCanExecuteChanged();
    }
}
