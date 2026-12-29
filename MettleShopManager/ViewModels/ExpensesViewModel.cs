using System.Collections.ObjectModel;
using MettleShopManager.Services;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class ExpensesViewModel : ViewModelBase
{
    public ObservableCollection<Expense> Expenses { get; } = new();

    private Expense? _selected;
    public Expense? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public ExpensesViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Expenses.Clear();
        using var db = new AppDbContext();
        foreach (var e in db.Expenses.Include(e => e.Vendor).Include(e => e.Client).OrderByDescending(e => e.Date))
            Expenses.Add(e);
    }

    private void New()
    {
        var win = new ExpenseEditWindow(new Expense());
        if (win.ShowRecord() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new ExpenseEditWindow(Selected);
        if (win.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete this expense (\"{Selected.Description}\")? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete expense", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Expenses.Find(Selected.Id);
        if (entity != null)
        {
            if (!string.IsNullOrWhiteSpace(entity.ReceiptFilePath))
                Services.AttachmentFileService.Delete(entity.ReceiptFilePath);
            db.Expenses.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
