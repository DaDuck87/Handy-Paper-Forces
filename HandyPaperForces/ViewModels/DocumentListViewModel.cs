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

    private string _search = "";
    public string Search { get => _search; set { if (Set(ref _search, value)) Reload(); } }
    public bool IsEstimates => Type == DocType.Estimate;
    public RelayCommand ConvertCommand { get; }
    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public DocumentListViewModel(DocType type)
    {
        Type = type;
        NewCommand = new RelayCommand(New);
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        ConvertCommand = new RelayCommand(() =>
        {
            if (Selected == null) return;
            var vm = new DocumentEditViewModel(DocType.Estimate, Selected.Id);
            vm.ConvertToInvoiceCommand.Execute(null);
            Reload();
        }, () => Selected != null && Type == DocType.Estimate && Selected.Status != "Converted");
        Reload();
    }

    public void Reload()
    {
        Documents.Clear();
        using var db = new AppDbContext();
        var q = (Search ?? "").Trim().ToLowerInvariant();
        foreach (var d in db.Documents.Include(d => d.Items).Include(d => d.Payments).Include(d => d.Project)
                     .Where(d => d.Type == Type).OrderByDescending(d => d.Number).ToList())
        {
            if (q.Length > 0 && !($"{d.Number} {d.CustomerName} {d.CustomerCompany} {d.Status} {d.Job} {d.Project?.Name}").ToLowerInvariant().Contains(q))
                continue;
            Documents.Add(d);
        }
    }

    private void New()
    {
        var win = new DocumentEditWindow(Type, null);
        if (win.ShowDialog() == true) Reload();
    }

    public void Edit()
    {
        if (Selected == null) return;
        var win = new DocumentEditWindow(Type, Selected.Id);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        using (var chk = new AppDbContext())
        {
            var d = chk.Documents.Include(x => x.Items).Include(x => x.Payments).FirstOrDefault(x => x.Id == Selected.Id);
            if (d != null && d.Type == DocType.Invoice && d.Payments.Count > 0 && d.Total > 0 && d.AmountPaid >= d.Total - 0.005m)
            {
                MessageBox.Show("This invoice is paid, so it's locked. Open it and remove its payments first if it really should be deleted.",
                    "Invoice is paid", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
        }
        var r = MessageBox.Show($"Delete {HandyPaperForces.Data.DocNumbers.Title(Type, Selected.Number)}? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Documents.Find(Selected.Id);
        if (entity != null)
        {
            // Expenses billed on this invoice become unbilled again (otherwise they stay marked
            // "billed" on an invoice that no longer exists and can never be billed again).
            foreach (var exp in db.Expenses.Where(x => x.DocumentId == entity.Id).ToList())
            {
                exp.IsBilled = false;
                exp.DocumentId = null;
                exp.BilledPrice = 0;
            }
            db.Documents.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
