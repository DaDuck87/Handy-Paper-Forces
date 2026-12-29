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

public class RfisViewModel : ViewModelBase
{
    public ObservableCollection<Rfi> Rfis { get; } = new();
    private Rfi? _selected;
    public Rfi? Selected { get => _selected; set => Set(ref _selected, value); }
    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public RfisViewModel()
    {
        NewCommand = new RelayCommand(() => { if (new RfiEditWindow(new Rfi()) { Owner = Application.Current.MainWindow }.ShowRecord() == true) Reload(); });
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Rfis.Clear();
        using var db = new AppDbContext();
        foreach (var r in db.Rfis.Include(r => r.Project).OrderByDescending(r => r.Number).ToList())
            Rfis.Add(r);
    }

    public void Edit()
    {
        if (Selected == null) return;
        if (new RfiEditWindow(Selected) { Owner = Application.Current.MainWindow }.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        if (MessageBox.Show($"Delete RFI:{Selected.Number}? It goes to the trash for 30 days.", "Delete RFI",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        using var db = new AppDbContext();
        var e = db.Rfis.Find(Selected.Id);
        if (e != null) { db.Rfis.Remove(e); db.SaveChanges(); }
        Reload();
    }
}

public class RfiEditViewModel : ViewModelBase
{
    public Rfi Model { get; }
    public ObservableCollection<Project?> Projects { get; } = new();
    private Project? _selectedProject;
    public Project? SelectedProject { get => _selectedProject; set => Set(ref _selectedProject, value); }
    public string[] PriorityOptions { get; } = { "Low", "Normal", "High", "Urgent" };
    public string[] StatusOptions { get; } = { "Open", "Answered", "Closed" };

    public RfiEditViewModel(Rfi source)
    {
        using var db = new AppDbContext();
        Projects.Add(null);
        foreach (var p in db.Projects.OrderBy(p => p.Name).ToList()) Projects.Add(p);

        Model = source.Id == 0
            ? new Rfi { Number = DocNumbers.Next(db.UsedNumbers("Rfi")) }
            : db.Rfis.AsNoTracking().First(r => r.Id == source.Id);
        Model.Project = null;
        if (Model.ProjectId is int pid) _selectedProject = Projects.FirstOrDefault(p => p?.Id == pid);
    }

    public bool Save()
    {
        using var db = new AppDbContext();
        if (Model.Id != 0)
        {
            var now = db.Rfis.AsNoTracking().FirstOrDefault(r => r.Id == Model.Id);
            if (now != null && now.Version != Model.Version)
            {
                LoadedVersion = Model.Version;
                if (!VersionOk(db, now, "RFI")) return false;
                Model.Version = now.Version; // overwrite: save against the newest version
            }
        }
        Model.ProjectId = SelectedProject?.Id;
        if (Model.Id == 0) Model.Number = Services.NumberGuard.Free(Model.Number, db.UsedNumbers("Rfi"), "RFI");
        Model.Project = null;
        if (Model.Status == "Answered" && Model.ResponseDate == null && !string.IsNullOrWhiteSpace(Model.Response))
            Model.ResponseDate = DateTime.Today;
        if (Model.Id == 0) db.Rfis.Add(Model); else db.Rfis.Update(Model);
        db.SaveChanges();
        return true;
    }
}
