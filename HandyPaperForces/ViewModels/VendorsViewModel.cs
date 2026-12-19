using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;

namespace HandyPaperForces.ViewModels;

public class VendorsViewModel : ViewModelBase
{
    public ObservableCollection<Vendor> Vendors { get; } = new();

    private Vendor? _selected;
    public Vendor? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public VendorsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Vendors.Clear();
        using var db = new AppDbContext();
        foreach (var v in db.Vendors.OrderBy(v => v.Name))
            Vendors.Add(v);
    }

    private void New()
    {
        var win = new VendorEditWindow(new Vendor());
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new VendorEditWindow(Selected);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete vendor \"{Selected.Name}\"? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete vendor", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Vendors.Find(Selected.Id);
        if (entity != null)
        {
            db.Vendors.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
