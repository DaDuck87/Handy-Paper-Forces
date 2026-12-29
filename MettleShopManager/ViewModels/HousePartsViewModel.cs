using System;
using MettleShopManager.Services;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class HousePartsViewModel : ViewModelBase
{
    public ObservableCollection<HousePart> HouseParts { get; } = new();

    private HousePart? _selected;
    public HousePart? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public HousePartsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        HouseParts.Clear();
        using var db = new AppDbContext();
        foreach (var h in db.HouseParts.OrderBy(h => h.PartNumber))
            HouseParts.Add(h);
    }

    private void New()
    {
        var win = new HousePartEditWindow(null);
        if (win.ShowRecord() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new HousePartEditWindow(Selected.Id);
        if (win.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete house part \"{Selected.PartNumber} - {Selected.Name}\"? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete house part", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.HouseParts.Find(Selected.Id);
        if (entity != null)
        {
            db.HouseParts.Remove(entity);
            try
            {
                db.SaveChanges();
            }
            catch (DbUpdateException)
            {
                MessageBox.Show("This house part is used as a component in another bill of materials. Remove it from there first.",
                    "Can't delete", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        Reload();
    }
}
