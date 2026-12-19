using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class PartsViewModel : ViewModelBase
{
    public ObservableCollection<Part> Parts { get; } = new();

    private Part? _selected;
    public Part? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public PartsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Parts.Clear();
        using var db = new AppDbContext();
        foreach (var p in db.Parts.Include(p => p.Vendor).OrderBy(p => p.PartNumber))
            Parts.Add(p);
    }

    private void New()
    {
        var win = new PartEditWindow(null);
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new PartEditWindow(Selected.Id);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete part \"{Selected.PartNumber} - {Selected.Name}\"? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete part", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Parts.Find(Selected.Id);
        if (entity != null)
        {
            db.Parts.Remove(entity);
            try
            {
                db.SaveChanges();
            }
            catch (DbUpdateException)
            {
                MessageBox.Show("This part is used in a bill of materials or a purchase order. Remove it from there first.",
                    "Can't delete", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        Reload();
    }
}
