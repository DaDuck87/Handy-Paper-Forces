using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;

namespace MettleShopManager.ViewModels;

public class ClientEditViewModel : ViewModelBase
{
    private readonly int _id;

    private string _company = "";
    public string Company { get => _company; set => Set(ref _company, value); }

    private string _contact = "";
    public string Contact { get => _contact; set => Set(ref _contact, value); }

    private string _email = "";
    public string Email { get => _email; set => Set(ref _email, value); }

    private string _phone = "";
    public string Phone { get => _phone; set => Set(ref _phone, value); }

    private string _address = "";
    public string Address { get => _address; set => Set(ref _address, value); }

    public bool IsNew => _id == 0;

    private string _displayName = "";
    public string DisplayName { get => _displayName; set => Set(ref _displayName, value); }
    private string _notes = "";
    public string Notes { get => _notes; set => Set(ref _notes, value); }

    /// <summary>"This looks like an existing client" warning (same name, email or phone).</summary>
    public string DuplicateWarning
    {
        get
        {
            var nm = (string.IsNullOrWhiteSpace(DisplayName) ? (string.IsNullOrWhiteSpace(Company) ? Contact : Company) : DisplayName).Trim().ToLowerInvariant();
            var em = Email.Trim().ToLowerInvariant();
            var ph = new string(Phone.Where(char.IsDigit).ToArray());
            if (nm == "" && em == "" && ph.Length < 7) return "";
            using var db = new MettleShopManager.Data.AppDbContext();
            foreach (var c in db.Clients.Where(c => c.Id != _id).ToList())
            {
                var cn = c.Name.Trim().ToLowerInvariant();
                var cph = new string(c.Phone.Where(char.IsDigit).ToArray());
                if (nm != "" && (cn == nm || c.Company.Trim().ToLowerInvariant() == nm))
                    return $"A client with this name already exists: {c.Name}. You can't save a second one with the same name.";
                if ((em != "" && c.Email.Trim().ToLowerInvariant() == em) || (ph.Length >= 7 && cph == ph))
                    return $"This looks like an existing client (same phone or email): {c.Name}.";
            }
            return "";
        }
    }
    public bool HasDuplicateWarning => DuplicateWarning != "";
    public void RefreshDuplicate() { OnPropertyChanged(nameof(DuplicateWarning)); OnPropertyChanged(nameof(HasDuplicateWarning)); }

    public ClientEditViewModel(Client client)
    {
        _id = client.Id;
        RememberVersion<Client>(_id);
        _company = client.Company;
        _contact = client.Contact;
        _email = client.Email;
        _phone = client.Phone;
        _address = client.Address;
        _displayName = client.DisplayName;
        _notes = client.Notes;
    }

    public bool Save()
    {
        if (!Services.InputCheck.Confirm(Email, Phone)) return false;
        using var db = new AppDbContext();
        Client entity = _id == 0 ? new Client() : db.Clients.Find(_id) ?? new Client();
        if (!VersionOk(db, entity, "client")) return false;

        entity.Company = Company.Trim();
        entity.Contact = Contact.Trim();
        entity.Email = Email.Trim();
        entity.Phone = Phone.Trim();
        entity.Address = Address.Trim();
        entity.DisplayName = DisplayName.Trim();
        entity.Notes = Notes.Trim();

        if (_id == 0) db.Clients.Add(entity);
        db.SaveChanges(); VersionSaved(entity);
        VersionSaved(entity);
        return true;
    }
}
