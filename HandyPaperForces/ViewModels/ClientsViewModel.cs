using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;

namespace HandyPaperForces.ViewModels;

public class ClientsViewModel : ViewModelBase
{
    public ObservableCollection<Client> Clients { get; } = new();

    private Client? _selected;
    public Client? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public ClientsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Clients.Clear();
        using var db = new AppDbContext();
        foreach (var c in db.Clients.OrderBy(c => c.Company))
            Clients.Add(c);
    }

    private void New()
    {
        var win = new ClientEditWindow(new Client());
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new ClientEditWindow(Selected);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete client \"{Selected.Company}\"? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete client", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Clients.Find(Selected.Id);
        if (entity != null)
        {
            db.Clients.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
