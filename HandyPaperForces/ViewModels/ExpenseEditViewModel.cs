using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using Microsoft.Win32;

namespace HandyPaperForces.ViewModels;

public class ExpenseEditViewModel : ViewModelBase
{
    private int _id;
    public bool IsSaved => _id != 0;

    public string[] CategoryOptions { get; } =
        { "Materials", "Supplies", "Fuel", "Tools", "Subcontractor", "Office", "Other" };

    public string[] PaymentMethodOptions { get; } = { "Cash", "Check", "Card", "Bank Transfer", "Other" };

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
    public decimal Amount { get => _amount; set => Set(ref _amount, value); }

    private string _paymentMethod = "Card";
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
        ? $"Billed on Invoice #{BilledInvoiceNumber}"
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

        using var db = new AppDbContext();
        foreach (var v in db.Vendors.OrderBy(v => v.Name))
            Vendors.Add(v);
        foreach (var c in db.Clients.OrderBy(c => c.Company))
            Clients.Add(c);

        Date = expense.Date;
        if (expense.VendorId is int vid) _selectedVendor = Vendors.FirstOrDefault(v => v.Id == vid);
        VendorName = expense.VendorName;
        Category = string.IsNullOrWhiteSpace(expense.Category) ? "Materials" : expense.Category;
        Description = expense.Description;
        Amount = expense.Amount;
        PaymentMethod = string.IsNullOrWhiteSpace(expense.PaymentMethod) ? "Card" : expense.PaymentMethod;
        Billable = expense.Billable;
        if (expense.ClientId is int cid) _selectedClient = Clients.FirstOrDefault(c => c.Id == cid);
        Notes = expense.Notes;
        ReceiptFilePath = expense.ReceiptFilePath;
        IsBilled = expense.IsBilled;

        if (expense.DocumentId is int docId)
        {
            var doc = db.Documents.Find(docId);
            BilledInvoiceNumber = doc?.Number;
        }

        AttachReceiptCommand = new RelayCommand(AttachReceipt, () => IsSaved);
        ViewReceiptCommand = new RelayCommand(ViewReceipt, () => HasReceipt);
        ClearReceiptCommand = new RelayCommand(ClearReceipt, () => HasReceipt);
    }

    public void Save()
    {
        using var db = new AppDbContext();
        Expense entity = _id == 0 ? new Expense() : db.Expenses.Find(_id) ?? new Expense();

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

        bool wasNew = _id == 0;
        if (wasNew) db.Expenses.Add(entity);
        db.SaveChanges();
        if (wasNew) _id = entity.Id;

        AttachReceiptCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSaved));
        OnPropertyChanged(nameof(BilledStatusText));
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
