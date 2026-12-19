using HandyPaperForces.Data;
using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

public class VendorEditViewModel : ViewModelBase
{
    private readonly int _id;

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private string _contact = "";
    public string Contact { get => _contact; set => Set(ref _contact, value); }

    private string _email = "";
    public string Email { get => _email; set => Set(ref _email, value); }

    private string _phone = "";
    public string Phone { get => _phone; set => Set(ref _phone, value); }

    private string _address = "";
    public string Address { get => _address; set => Set(ref _address, value); }

    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    private bool _is1099Subcontractor;
    public bool Is1099Subcontractor { get => _is1099Subcontractor; set => Set(ref _is1099Subcontractor, value); }

    private string _taxId = "";
    public string TaxId { get => _taxId; set => Set(ref _taxId, value); }

    public VendorEditViewModel(Vendor vendor)
    {
        _id = vendor.Id;
        _name = vendor.Name;
        _contact = vendor.Contact;
        _email = vendor.Email;
        _phone = vendor.Phone;
        _address = vendor.Address;
        _notes = vendor.Notes;
        _is1099Subcontractor = vendor.Is1099Subcontractor;
        _taxId = vendor.TaxId;
    }

    public void Save()
    {
        using var db = new AppDbContext();
        Vendor entity = _id == 0 ? new Vendor() : db.Vendors.Find(_id) ?? new Vendor();

        entity.Name = Name.Trim();
        entity.Contact = Contact.Trim();
        entity.Email = Email.Trim();
        entity.Phone = Phone.Trim();
        entity.Address = Address.Trim();
        entity.Notes = Notes.Trim();
        entity.Is1099Subcontractor = Is1099Subcontractor;
        entity.TaxId = TaxId.Trim();

        if (_id == 0) db.Vendors.Add(entity);
        db.SaveChanges();
    }
}
