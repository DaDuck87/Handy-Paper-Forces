using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class UsersViewModel : ViewModelBase
{
    public ObservableCollection<User> Users { get; } = new();

    private User? _selected;
    public User? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public UsersViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Users.Clear();
        if (!CurrentSession.RequireAdmin("see user accounts", quiet: true)) return;
        using var db = new AppDbContext();
        foreach (var u in db.Users.Include(u => u.Employee).OrderBy(u => u.Username))
            Users.Add(u);
    }

    private void New()
    {
        if (!CurrentSession.RequireAdmin("add users")) return;
        var win = new UserEditWindow(new User());
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null || !CurrentSession.RequireAdmin("edit users")) return;
        var win = new UserEditWindow(Selected);
        if (win.ShowDialog() == true) Reload();
    }

    /// <summary>The Manager box in the list: saves right away, then shows what was saved.</summary>
    public void SetManager(User u, bool manager)
    {
        var error = UserEditViewModel.SetManager(u.Id, manager);
        if (error != null) MessageBox.Show(error, "Can't change Manager", MessageBoxButton.OK, MessageBoxImage.Warning);
        Reload();
        Selected = Users.FirstOrDefault(x => x.Id == u.Id);
    }

    private void Delete()
    {
        if (Selected == null || !CurrentSession.RequireAdmin("delete users")) return;
        if (Selected.Id == CurrentSession.CurrentUser?.Id)
        {
            MessageBox.Show("You can't delete the account you're currently logged in as.", "Can't delete",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var r = MessageBox.Show($"Delete user \"{Selected.Username}\"? This cannot be undone.",
            "Delete user", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Users.Find(Selected.Id);
        if (entity != null && entity.Role == "Admin" && entity.Active && !db.Users.Any(u => u.Id != entity.Id && u.Role == "Admin" && u.Active))
        {
            MessageBox.Show("This is the only active Admin account, so it can't be deleted.", "Can't delete",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (entity != null)
        {
            db.Users.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
