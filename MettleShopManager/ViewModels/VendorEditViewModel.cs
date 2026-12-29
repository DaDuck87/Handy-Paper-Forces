using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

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

    private string _code = "";
    public string Code { get => _code; set => Set(ref _code, value); }
    private string _terms = "";
    public string Terms { get => _terms; set => Set(ref _terms, value); }
    private int _leadDays;
    public int LeadDays { get => _leadDays; set => Set(ref _leadDays, value); }
    private int _quality;
    public int Quality { get => _quality; set => Set(ref _quality, System.Math.Clamp(value, 0, 5)); }
    private bool _approved = true;
    public bool Approved { get => _approved; set => Set(ref _approved, value); }

    public VendorEditViewModel(Vendor vendor)
    {
        _id = vendor.Id;
        RememberVersion<Vendor>(_id);
        _name = vendor.Name;
        _contact = vendor.Contact;
        _email = vendor.Email;
        _phone = vendor.Phone;
        _address = vendor.Address;
        _notes = vendor.Notes;
        _is1099Subcontractor = vendor.Is1099Subcontractor;
        _taxId = vendor.TaxId;
        _code = vendor.Code;
        _terms = vendor.Terms;
        _leadDays = vendor.LeadDays;
        _quality = vendor.Quality;
        _approved = vendor.Approved;
    }

    /// <summary>Returns an error message when another vendor already has this name.</summary>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Name)) return "Vendor name is required.";
        using var db = new AppDbContext();
        var n = Name.Trim().ToLower();
        return db.Vendors.Any(v => v.Id != _id && v.Name.ToLower() == n) ? "A vendor with that name already exists." : null;
    }

    public bool Save()
    {
        if (!Services.InputCheck.Confirm(Email, Phone)) return false;
        using var db = new AppDbContext();
        Vendor entity = _id == 0 ? new Vendor() : db.Vendors.Find(_id) ?? new Vendor();
        if (!VersionOk(db, entity, "vendor")) return false;

        entity.Name = Name.Trim();
        entity.Contact = Contact.Trim();
        entity.Email = Email.Trim();
        entity.Phone = Phone.Trim();
        entity.Address = Address.Trim();
        entity.Notes = Notes.Trim();
        entity.Is1099Subcontractor = Is1099Subcontractor;
        entity.TaxId = TaxId.Trim();
        entity.Code = Code.Trim();
        entity.Terms = Terms.Trim();
        entity.LeadDays = LeadDays;
        entity.Quality = Quality;
        entity.Approved = Approved;

        if (_id == 0) db.Vendors.Add(entity);
        db.SaveChanges(); VersionSaved(entity);
        VersionSaved(entity);
        return true;
    }
}
