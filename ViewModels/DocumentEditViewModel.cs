using System;
using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class DocumentEditViewModel : ViewModelBase
{
    private readonly int? _id;
    public DocType Type { get; }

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
    public RelayCommand RemoveItemCommand { get; }

    private DocItemEditViewModel? _selectedItem;
    public DocItemEditViewModel? SelectedItem
    {
        get => _selectedItem;
        set => Set(ref _selectedItem, value);
    }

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
            var doc = db.Documents.Include(d => d.Items).First(d => d.Id == docId);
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

            foreach (var it in doc.Items)
                Items.Add(new DocItemEditViewModel
                {
                    Id = it.Id,
                    Category = it.Category,
                    Description = it.Description,
                    Qty = it.Qty,
                    Rate = it.Rate
                });
        }
        else
        {
            var max = db.Documents.Where(d => d.Type == type).Select(d => (int?)d.Number).Max() ?? (type == DocType.Invoice ? 1000 : 2000);
            Number = max + 1;
        }

        AddItemCommand = new RelayCommand(() => Items.Add(new DocItemEditViewModel { Qty = 1 }));
        RemoveItemCommand = new RelayCommand(
            () => { if (SelectedItem != null) Items.Remove(SelectedItem); },
            () => SelectedItem != null);

        Items.CollectionChanged += (_, _) => OnPropertyChanged(nameof(Total));
    }

    public void RecalcTotal() => OnPropertyChanged(nameof(Total));

    public void Save()
    {
        using var db = new AppDbContext();
        Document entity = _id is int id
            ? db.Documents.Include(d => d.Items).First(d => d.Id == id)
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

        if (_id == null) db.Documents.Add(entity);
        db.SaveChanges();
    }
}
