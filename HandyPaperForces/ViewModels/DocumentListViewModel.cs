using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class DocumentListViewModel : ViewModelBase
{
    public DocType Type { get; }
    public string Title => Type == DocType.Invoice ? "Invoices" : "Estimates";

    public ObservableCollection<Document> Documents { get; } = new();

    private Document? _selected;
    public Document? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public DocumentListViewModel(DocType type)
    {
        Type = type;
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Documents.Clear();
        using var db = new AppDbContext();
        foreach (var d in db.Documents.Include(d => d.Items).Include(d => d.Payments).Where(d => d.Type == Type).OrderByDescending(d => d.Number))
            Documents.Add(d);
    }

    private void New()
    {
        var win = new DocumentEditWindow(Type, null);
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new DocumentEditWindow(Type, Selected.Id);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete {Type} #{Selected.Number}? This cannot be undone.",
            "Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Documents.Find(Selected.Id);
        if (entity != null)
        {
            db.Documents.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
