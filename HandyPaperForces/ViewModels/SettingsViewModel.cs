using System;
using System.IO;
using System.Windows.Media.Imaging;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using Microsoft.Win32;

namespace HandyPaperForces.ViewModels;

public class SettingsViewModel : ViewModelBase
{
    private readonly int _id;

    private string _name = "";
    public string Name { get => _name; set => Set(ref _name, value); }

    private string _address = "";
    public string Address { get => _address; set => Set(ref _address, value); }

    private string _phone = "";
    public string Phone { get => _phone; set => Set(ref _phone, value); }

    private string _email = "";
    public string Email { get => _email; set => Set(ref _email, value); }

    private string _website = "";
    public string Website { get => _website; set => Set(ref _website, value); }

    private string _shopHours = "";
    public string ShopHours { get => _shopHours; set => Set(ref _shopHours, value); }

    private byte[]? _logo;
    public byte[]? Logo
    {
        get => _logo;
        set { Set(ref _logo, value); OnPropertyChanged(nameof(LogoPreview)); }
    }

    public BitmapImage? LogoPreview
    {
        get
        {
            if (Logo == null || Logo.Length == 0) return null;
            using var ms = new MemoryStream(Logo);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = ms;
            img.EndInit();
            img.Freeze();
            return img;
        }
    }

    private string _paymentInstructions = "";
    public string PaymentInstructions { get => _paymentInstructions; set => Set(ref _paymentInstructions, value); }

    private bool _payLinkEnabled;
    public bool PayLinkEnabled { get => _payLinkEnabled; set => Set(ref _payLinkEnabled, value); }

    private string _payLinkUrl = "";
    public string PayLinkUrl { get => _payLinkUrl; set => Set(ref _payLinkUrl, value); }

    public RelayCommand PickLogoCommand { get; }
    public RelayCommand ClearLogoCommand { get; }

    public SettingsViewModel()
    {
        using var db = new AppDbContext();
        var company = db.Companies.Find(1);
        if (company == null)
        {
            company = new Company { Id = 1 };
            db.Companies.Add(company);
            db.SaveChanges();
        }

        _id = company.Id;
        Name = company.Name;
        Address = company.Address;
        Phone = company.Phone;
        Email = company.Email;
        Website = company.Website;
        ShopHours = company.ShopHours;
        Logo = company.Logo;
        PaymentInstructions = company.PaymentInstructions;
        PayLinkEnabled = company.PayLinkEnabled;
        PayLinkUrl = company.PayLinkUrl;

        PickLogoCommand = new RelayCommand(_ =>
        {
            var dlg = new OpenFileDialog
            {
                Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
            };
            if (dlg.ShowDialog() == true)
            {
                Logo = File.ReadAllBytes(dlg.FileName);
            }
        });

        ClearLogoCommand = new RelayCommand(_ => Logo = null);
    }

    public void Save()
    {
        using var db = new AppDbContext();
        var company = db.Companies.Find(_id) ?? new Company { Id = _id };
        company.Name = Name.Trim();
        company.Address = Address.Trim();
        company.Phone = Phone.Trim();
        company.Email = Email.Trim();
        company.Website = Website.Trim();
        company.ShopHours = ShopHours.Trim();
        company.Logo = Logo;
        company.PaymentInstructions = PaymentInstructions.Trim();
        company.PayLinkEnabled = PayLinkEnabled;
        company.PayLinkUrl = PayLinkUrl.Trim();

        if (db.Entry(company).State == Microsoft.EntityFrameworkCore.EntityState.Detached)
            db.Companies.Add(company);

        db.SaveChanges();
    }
}
