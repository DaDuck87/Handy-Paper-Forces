using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class ProjectsViewModel : ViewModelBase
{
    public ObservableCollection<Project> Projects { get; } = new();

    private Project? _selected;
    public Project? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public ProjectsViewModel()
    {
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Projects.Clear();
        using var db = new AppDbContext();
        foreach (var p in db.Projects.Include(p => p.Client).OrderByDescending(p => p.StartDate))
            Projects.Add(p);
    }

    private void New()
    {
        var win = new ProjectEditWindow(null);
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new ProjectEditWindow(Selected.Id);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete project \"{Selected.Name}\"? This also deletes its tasks and attachments. It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Projects.Find(Selected.Id);
        if (entity != null)
        {
            db.Projects.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
