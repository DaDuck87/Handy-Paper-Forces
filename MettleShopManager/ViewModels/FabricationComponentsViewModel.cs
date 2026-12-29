using System.Collections.ObjectModel;
using MettleShopManager.Services;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;
using MettleShopManager.Views;

namespace MettleShopManager.ViewModels;

public class FabricationComponentsViewModel : ViewModelBase
{
    public ObservableCollection<FabricationComponent> Components { get; } = new();

    private FabricationComponent? _selected;
    public FabricationComponent? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public FabricationComponentsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Components.Clear();
        using var db = new AppDbContext();
        foreach (var c in db.FabricationComponents.Include(c => c.SystemType).OrderBy(c => c.Group).ThenBy(c => c.Name))
            Components.Add(c);
    }

    private void New()
    {
        var win = new FabricationComponentEditWindow(new FabricationComponent());
        if (win.ShowRecord() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new FabricationComponentEditWindow(Selected);
        if (win.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete component \"{Selected.Name}\"? This cannot be undone.",
            "Delete component", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.FabricationComponents.Find(Selected.Id);
        if (entity != null)
        {
            db.FabricationComponents.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
