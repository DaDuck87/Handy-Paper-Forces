using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media.Imaging;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using Microsoft.Win32;

namespace HandyPaperForces.ViewModels;

public class AutoLockOption
{
    public int Minutes { get; set; }
    public string Label { get; set; } = "";
    public override string ToString() => Label;
}

/// <summary>Backs the tabbed Settings window: General, Users, Data &amp; backups, Price list, Activity.</summary>
public class SettingsViewModel : ViewModelBase
{
    private readonly int _id;

    public bool IsAdmin => CurrentSession.IsAdmin;

    // ---------------- Appearance (this computer) ----------------
    public string[] ThemeOptions { get; } = { "Light", "Dark", "System" };
    private string _theme = AppConfig.GetTheme();
    public string Theme { get => _theme; set => Set(ref _theme, value); }
    private readonly string _themeAtOpen = AppConfig.GetTheme();

    public AutoLockOption[] AutoLockOptions { get; } =
    {
        new() { Minutes = 0, Label = "Never" },
        new() { Minutes = 5, Label = "5 minutes" },
        new() { Minutes = 15, Label = "15 minutes" },
        new() { Minutes = 30, Label = "30 minutes" },
        new() { Minutes = 60, Label = "1 hour" },
    };
    private AutoLockOption? _autoLock;
    public AutoLockOption? AutoLock { get => _autoLock; set => Set(ref _autoLock, value); }

    // ---------------- Company information ----------------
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

    private decimal _taxSetAsidePct;
    public decimal TaxSetAsidePct { get => _taxSetAsidePct; set => Set(ref _taxSetAsidePct, value); }
    private decimal _mileageRate;
    public decimal MileageRate { get => _mileageRate; set => Set(ref _mileageRate, value); }
    private decimal _laborRate1;
    public decimal LaborRate1 { get => _laborRate1; set => Set(ref _laborRate1, value); }
    private decimal _laborRate2;
    public decimal LaborRate2 { get => _laborRate2; set => Set(ref _laborRate2, value); }

    private byte[]? _logo;
    public byte[]? Logo { get => _logo; set { Set(ref _logo, value); OnPropertyChanged(nameof(LogoPreview)); } }
    public BitmapImage? LogoPreview => ToImage(Logo);

    private byte[]? _payQrImage;
    public byte[]? PayQrImage { get => _payQrImage; set { Set(ref _payQrImage, value); OnPropertyChanged(nameof(PayQrPreview)); } }
    public BitmapImage? PayQrPreview => ToImage(PayQrImage);

    private string _paymentInstructions = "";
    public string PaymentInstructions { get => _paymentInstructions; set => Set(ref _paymentInstructions, value); }
    private bool _payLinkEnabled;
    public bool PayLinkEnabled { get => _payLinkEnabled; set => Set(ref _payLinkEnabled, value); }
    private string _payLinkUrl = "";
    public string PayLinkUrl { get => _payLinkUrl; set => Set(ref _payLinkUrl, value); }

    // ---------------- Shop hours ----------------
    private string _shopHours = "";
    public string ShopHours { get => _shopHours; set => Set(ref _shopHours, value); }
    private bool _shopHoursEnabled;
    public bool ShopHoursEnabled { get => _shopHoursEnabled; set => Set(ref _shopHoursEnabled, value); }
    private string _shopOpen = "07:00";
    public string ShopOpen { get => _shopOpen; set => Set(ref _shopOpen, value); }
    private string _shopClose = "15:30";
    public string ShopClose { get => _shopClose; set => Set(ref _shopClose, value); }
    private readonly bool[] _days = new bool[7];
    public bool DaySun { get => _days[0]; set { _days[0] = value; OnPropertyChanged(); } }
    public bool DayMon { get => _days[1]; set { _days[1] = value; OnPropertyChanged(); } }
    public bool DayTue { get => _days[2]; set { _days[2] = value; OnPropertyChanged(); } }
    public bool DayWed { get => _days[3]; set { _days[3] = value; OnPropertyChanged(); } }
    public bool DayThu { get => _days[4]; set { _days[4] = value; OnPropertyChanged(); } }
    public bool DayFri { get => _days[5]; set { _days[5] = value; OnPropertyChanged(); } }
    public bool DaySat { get => _days[6]; set { _days[6] = value; OnPropertyChanged(); } }

    private string _savedMessage = "";
    public string SavedMessage { get => _savedMessage; set => Set(ref _savedMessage, value); }

    public RelayCommand PickLogoCommand { get; }
    public RelayCommand ClearLogoCommand { get; }
    public RelayCommand PickQrCommand { get; }
    public RelayCommand ClearQrCommand { get; }
    public RelayCommand SaveCompanyCommand { get; }

    // ---------------- App updates ----------------
    public string AppVersion => $"Installed version: v{UpdateService.CurrentVersion}";
    private string _updateStatusText = "";
    public string UpdateStatusText { get => _updateStatusText; set => Set(ref _updateStatusText, value); }
    private bool _isCheckingForUpdate;
    public bool IsCheckingForUpdate
    {
        get => _isCheckingForUpdate;
        set { Set(ref _isCheckingForUpdate, value); CheckForUpdateCommand.RaiseCanExecuteChanged(); }
    }
    private bool _isUpdateAvailable;
    public bool IsUpdateAvailable { get => _isUpdateAvailable; set { Set(ref _isUpdateAvailable, value); InstallUpdateCommand.RaiseCanExecuteChanged(); } }
    private UpdateService.UpdateInfo? _pendingUpdate;
    public RelayCommand CheckForUpdateCommand { get; }
    public RelayCommand InstallUpdateCommand { get; }

    // ---------------- Owner recovery key ----------------
    private bool _hasRecoveryKey;
    public bool HasRecoveryKey { get => _hasRecoveryKey; set { Set(ref _hasRecoveryKey, value); OnPropertyChanged(nameof(RecoveryStatusText)); OnPropertyChanged(nameof(RecoveryButtonText)); } }
    public string RecoveryStatusText => HasRecoveryKey
        ? "A recovery key is set. Use it on the sign-in screen (\"Forgot password?\") if an owner forgets their password."
        : "No recovery key yet. Create one so a forgotten owner password can be reset.";
    public string RecoveryButtonText => HasRecoveryKey ? "Create a new recovery key" : "Create recovery key";
    private string _newRecoveryKey = "";
    public string NewRecoveryKey { get => _newRecoveryKey; set { Set(ref _newRecoveryKey, value); OnPropertyChanged(nameof(ShowNewRecoveryKey)); } }
    public bool ShowNewRecoveryKey => !string.IsNullOrEmpty(NewRecoveryKey);
    public RelayCommand CreateRecoveryKeyCommand { get; }

    // ---------------- Price list ----------------
    public string[] PriceCategories { get; } = { "Labor / Service", "Materials", "Equipment", "Subcontractor", "Fees", "Other" };
    public ObservableCollection<PriceListItem> PriceList { get; } = new();
    private PriceListItem? _selectedPriceItem;
    public PriceListItem? SelectedPriceItem { get => _selectedPriceItem; set => Set(ref _selectedPriceItem, value); }
    public RelayCommand AddPriceItemCommand { get; }
    public RelayCommand DeletePriceItemCommand { get; }
    public RelayCommand SavePriceListCommand { get; }

    // ---------------- Activity ----------------
    public ObservableCollection<ActivityLogEntry> Activity { get; } = new();
    public RelayCommand RefreshActivityCommand { get; }

    // ---------------- Data & backups (shared view model) ----------------
    public DataSettingsViewModel Data { get; } = new();

    /// <summary>Set when the theme was changed, so the window can offer a restart.</summary>
    public bool ThemeChanged => Theme != _themeAtOpen;

    /// <summary>Days off and short days (holidays, shutdowns, half days, a Saturday worked).</summary>
    public ObservableCollection<DayExceptionRow> DayExceptions { get; } = new();
    private DayExceptionRow? _selectedDayException;
    public DayExceptionRow? SelectedDayException { get => _selectedDayException; set => Set(ref _selectedDayException, value); }
    public RelayCommand AddDayOffCommand => new(() =>
    {
        var last = DayExceptions.Count > 0 ? DayExceptions.Max(d => d.Date) : DateTime.Today;
        var row = new DayExceptionRow { Date = last.AddDays(DayExceptions.Count > 0 ? 1 : 0).Date, Closed = true, Open = ShopOpen, Close = ShopClose };
        DayExceptions.Add(row);
        SelectedDayException = row;
    });
    public RelayCommand RemoveDayOffCommand => new(() => { if (SelectedDayException != null) DayExceptions.Remove(SelectedDayException); });

    public class DayExceptionRow : ViewModelBase
    {
        private DateTime _date = DateTime.Today;
        public DateTime Date { get => _date; set { if (Set(ref _date, value.Date)) OnPropertyChanged(nameof(DayName)); } }
        public string DayName => Date.ToString("ddd");
        private bool _closed = true;
        public bool Closed { get => _closed; set { if (Set(ref _closed, value)) OnPropertyChanged(nameof(IsOpen)); } }
        public bool IsOpen => !Closed;
        public string Open { get; set; } = "";
        public string Close { get; set; } = "";
        public string Note { get; set; } = "";
    }

    public SettingsViewModel()
    {
        using var db = new AppDbContext();
        foreach (var x in db.ShopDayExceptions.OrderBy(x => x.Date).ToList())
            DayExceptions.Add(new DayExceptionRow { Date = x.Date, Closed = x.Closed, Open = x.Open, Close = x.Close, Note = x.Note });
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
        TaxSetAsidePct = company.TaxSetAsidePct;
        MileageRate = company.MileageRate;
        LaborRate1 = company.LaborRate1;
        LaborRate2 = company.LaborRate2;
        Logo = company.Logo;
        PayQrImage = company.PayQrImage;
        PaymentInstructions = company.PaymentInstructions;
        PayLinkEnabled = company.PayLinkEnabled;
        PayLinkUrl = company.PayLinkUrl;
        ShopHours = company.ShopHours;
        ShopHoursEnabled = company.ShopHoursEnabled;
        ShopOpen = string.IsNullOrWhiteSpace(company.ShopOpen) ? "07:00" : company.ShopOpen;
        ShopClose = string.IsNullOrWhiteSpace(company.ShopClose) ? "15:30" : company.ShopClose;
        var days = ShopCalendar.ParseDays(company.WorkingDays);
        for (int i = 0; i < 7; i++) _days[i] = days[i];
        HasRecoveryKey = !string.IsNullOrEmpty(company.RecoveryKeyHash);

        var lockMin = AppConfig.GetAutoLockMinutes();
        AutoLock = AutoLockOptions.FirstOrDefault(o => o.Minutes == lockMin) ?? AutoLockOptions[0];

        foreach (var p in db.PriceListItems.ToList().OrderBy(p => p.Description))
            PriceList.Add(p);

        PickLogoCommand = new RelayCommand(() => { var b = PickImage(); if (b != null) Logo = b; });
        ClearLogoCommand = new RelayCommand(() => Logo = null);
        PickQrCommand = new RelayCommand(() => { var b = PickImage(); if (b != null) PayQrImage = b; });
        ClearQrCommand = new RelayCommand(() => PayQrImage = null);
        SaveCompanyCommand = new RelayCommand(SaveAll);

        CheckForUpdateCommand = new RelayCommand(async _ => await CheckForUpdateAsync(), _ => !IsCheckingForUpdate);
        InstallUpdateCommand = new RelayCommand(async _ => await InstallUpdateAsync(), _ => IsUpdateAvailable && !IsCheckingForUpdate);

        CreateRecoveryKeyCommand = new RelayCommand(CreateRecoveryKey);

        AddPriceItemCommand = new RelayCommand(() =>
        {
            var item = new PriceListItem { Description = "New item", Category = PriceCategories[0] };
            PriceList.Add(item);
            SelectedPriceItem = item;
        });
        DeletePriceItemCommand = new RelayCommand(() => { if (SelectedPriceItem != null) PriceList.Remove(SelectedPriceItem); }, () => SelectedPriceItem != null);
        SavePriceListCommand = new RelayCommand(SavePriceList);

        RefreshActivityCommand = new RelayCommand(LoadActivity);
        LoadActivity();
    }

    private static BitmapImage? ToImage(byte[]? bytes)
    {
        if (bytes == null || bytes.Length == 0) return null;
        try
        {
            using var ms = new MemoryStream(bytes);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = ms;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch { return null; }
    }

    private static byte[]? PickImage()
    {
        var dlg = new OpenFileDialog { Filter = "Image files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
        return dlg.ShowDialog() == true ? File.ReadAllBytes(dlg.FileName) : null;
    }

    private static bool IsTime(string s) => Regex.IsMatch(s.Trim(), @"^([01]?\d|2[0-3]):[0-5]\d$");

    /// <summary>Saves appearance (this computer) and, for owners, company information.
    /// Returns an error message or null.</summary>
    public string? Save()
    {
        AppConfig.SetTheme(Theme);
        AppConfig.SetAutoLockMinutes(AutoLock?.Minutes ?? 0);

        if (!IsAdmin) return null;
        if (!CurrentSession.RequireAdmin("change company settings", quiet: true))
            return "Only an Admin can change company settings.";

        if (!IsTime(ShopOpen) || !IsTime(ShopClose) || TimeSpan.Parse(ShopClose.Trim()) <= TimeSpan.Parse(ShopOpen.Trim()))
            return "Shop open/close times must look like 07:00 or 15:30, with closing after opening.";
        if (!_days.Any(d => d))
            return "Pick at least one working day.";
        foreach (var x in DayExceptions)
        {
            if (!x.Closed && (!IsTime(x.Open) || !IsTime(x.Close) || TimeSpan.Parse(x.Close.Trim()) <= TimeSpan.Parse(x.Open.Trim())))
                return $"Days off and short days, {x.Date:MM/dd/yyyy}: open and close times must look like 08:00 or 12:00, with closing after opening (or tick Closed).";
        }
        if (DayExceptions.GroupBy(x => x.Date.Date).FirstOrDefault(g => g.Count() > 1) is { } dup)
            return $"Days off and short days: {dup.Key:MM/dd/yyyy} is listed more than once.";

        using var db = new AppDbContext();
        var company = db.Companies.Find(_id) ?? new Company { Id = _id };
        company.Name = Name.Trim();
        company.Address = Address.Trim();
        company.Phone = Phone.Trim();
        company.Email = Email.Trim();
        company.Website = Website.Trim();
        company.TaxSetAsidePct = TaxSetAsidePct;
        company.MileageRate = MileageRate;
        company.LaborRate1 = LaborRate1;
        company.LaborRate2 = LaborRate2;
        company.Logo = Logo;
        company.PayQrImage = PayQrImage;
        company.PaymentInstructions = PaymentInstructions.Trim();
        company.PayLinkEnabled = PayLinkEnabled;
        company.PayLinkUrl = PayLinkUrl.Trim();
        company.ShopHours = ShopHours.Trim();
        company.ShopHoursEnabled = true;
        company.ShopOpen = ShopOpen.Trim();
        company.ShopClose = ShopClose.Trim();
        company.WorkingDays = new string(_days.Select(d => d ? '1' : '0').ToArray());

        if (db.Entry(company).State == Microsoft.EntityFrameworkCore.EntityState.Detached)
            db.Companies.Add(company);
        db.ShopDayExceptions.RemoveRange(db.ShopDayExceptions.ToList());
        foreach (var x in DayExceptions.OrderBy(x => x.Date))
            db.ShopDayExceptions.Add(new ShopDayException
            {
                Date = x.Date.Date, Closed = x.Closed, Note = (x.Note ?? "").Trim(),
                Open = x.Closed ? "" : x.Open.Trim(), Close = x.Closed ? "" : x.Close.Trim(),
            });
        db.SaveChanges();

        ShopCalendar.Load(company);
        ShopCalendar.LoadExceptions(db.ShopDayExceptions.ToList());
        return null;
    }

    private void SaveAll()
    {
        var err = Save();
        if (err != null)
        {
            MessageBox.Show(err, "Check settings", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        SavedMessage = $"Saved at {DateTime.Now:t}. New invoices and previews use it.";
        LoadActivity();
    }

    private async System.Threading.Tasks.Task CheckForUpdateAsync()
    {
        IsCheckingForUpdate = true;
        UpdateStatusText = "Checking for updates...";
        IsUpdateAvailable = false;
        _pendingUpdate = null;
        try
        {
            var info = await UpdateService.CheckForUpdateAsync();
            if (info == null)
                UpdateStatusText = $"You have the latest version (v{UpdateService.CurrentVersion}).";
            else
            {
                _pendingUpdate = info;
                IsUpdateAvailable = true;
                UpdateStatusText = $"Version {info.Version} is available.";
            }
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Could not check for updates: {ex.Message}";
        }
        finally
        {
            IsCheckingForUpdate = false;
        }
    }

    private async System.Threading.Tasks.Task InstallUpdateAsync()
    {
        if (_pendingUpdate == null) return;
        if (!UnsavedChangesGuard.AskBeforeUpdate(Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive))) return;
        IsCheckingForUpdate = true;
        try
        {
            await UpdateService.DownloadAndInstallAsync(_pendingUpdate, t => UpdateStatusText = t);
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Update failed: {ex.Message}";
            IsCheckingForUpdate = false;
        }
    }

    private void CreateRecoveryKey()
    {
        if (!CurrentSession.RequireAdmin("make a recovery key")) return;
        if (HasRecoveryKey && MessageBox.Show("This replaces the old recovery key. Continue?", "Recovery key",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        var key = RecoveryService.CreateKey(_id);

        HasRecoveryKey = true;
        NewRecoveryKey = key;
    }

    public static string NormalizeRecoveryKey(string key) => RecoveryService.Normalize(key);

    private void SavePriceList()
    {
        if (!CurrentSession.RequireAdmin("change the price list")) return;
        if (PriceList.Any(p => string.IsNullOrWhiteSpace(p.Description)))
        {
            MessageBox.Show("Every price list item needs a description.", "Price list", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        using var db = new AppDbContext();
        var keepIds = PriceList.Where(p => p.Id != 0).Select(p => p.Id).ToHashSet();
        db.PriceListItems.RemoveRange(db.PriceListItems.Where(p => !keepIds.Contains(p.Id)).ToList());
        foreach (var p in PriceList)
        {
            if (p.Id == 0)
                db.PriceListItems.Add(new PriceListItem { Description = p.Description.Trim(), Category = p.Category, Rate = p.Rate });
            else
            {
                var e = db.PriceListItems.Find(p.Id);
                if (e == null) continue;
                e.Description = p.Description.Trim();
                e.Category = p.Category;
                e.Rate = p.Rate;
            }
        }
        db.SaveChanges();

        PriceList.Clear();
        foreach (var p in db.PriceListItems.ToList().OrderBy(p => p.Description))
            PriceList.Add(p);
        MessageBox.Show("Price list saved. Pick items on invoices and estimates with \"From price list\".", "Price list",
            MessageBoxButton.OK, MessageBoxImage.Information);
        LoadActivity();
    }

    private void LoadActivity()
    {
        Activity.Clear();
        if (!CurrentSession.RequireAdmin("see the activity log", quiet: true)) return;
        try
        {
            using var db = new AppDbContext();
            foreach (var a in db.ActivityLog.OrderByDescending(a => a.Id).Take(200).ToList())
                Activity.Add(a);
        }
        catch { /* best-effort */ }
    }
}
