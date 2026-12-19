using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class MileageViewModel : ViewModelBase
{
    public ObservableCollection<MileageEntry> Entries { get; } = new();

    private MileageEntry? _selected;
    public MileageEntry? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public MileageViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Entries.Clear();
        using var db = new AppDbContext();
        foreach (var m in db.MileageEntries.Include(m => m.Employee).OrderByDescending(m => m.Date))
            Entries.Add(m);
    }

    private void New()
    {
        var win = new MileageEditWindow(new MileageEntry());
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new MileageEditWindow(Selected);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show("Delete this mileage entry? This cannot be undone.",
            "Delete entry", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.MileageEntries.Find(Selected.Id);
        if (entity != null)
        {
            db.MileageEntries.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
