using HandyPaperForces.Data;
using HandyPaperForces.Models;

namespace HandyPaperForces.ViewModels;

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

    public ClientEditViewModel(Client client)
    {
        _id = client.Id;
        _company = client.Company;
        _contact = client.Contact;
        _email = client.Email;
        _phone = client.Phone;
        _address = client.Address;
    }

    public void Save()
    {
        using var db = new AppDbContext();
        Client entity = _id == 0 ? new Client() : db.Clients.Find(_id) ?? new Client();

        entity.Company = Company.Trim();
        entity.Contact = Contact.Trim();
        entity.Email = Email.Trim();
        entity.Phone = Phone.Trim();
        entity.Address = Address.Trim();

        if (_id == 0) db.Clients.Add(entity);
        db.SaveChanges();
    }
}
