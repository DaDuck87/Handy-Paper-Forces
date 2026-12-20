using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;

namespace HandyPaperForces.ViewModels;

public class GlobalSearchViewModel : ViewModelBase
{
    private string _searchText = "";
    public string SearchText { get => _searchText; set => Set(ref _searchText, value); }

    public ObservableCollection<SearchResultRow> Results { get; } = new();

    public RelayCommand SearchCommand { get; }

    public GlobalSearchViewModel()
    {
        SearchCommand = new RelayCommand(Search, () => !string.IsNullOrWhiteSpace(SearchText));
    }

    public void Search()
    {
        Results.Clear();
        var term = SearchText.Trim();
        if (term.Length == 0) return;

        using var db = new AppDbContext();

        bool Matches(string? s) => !string.IsNullOrEmpty(s) && s.Contains(term, StringComparison.OrdinalIgnoreCase);

        foreach (var c in db.Clients.ToList())
            if (Matches(c.Company) || Matches(c.Contact) || Matches(c.Email) || Matches(c.Phone))
                Results.Add(new SearchResultRow
                {
                    TypeLabel = "Client",
                    Title = c.Company,
                    Detail = c.Contact,
                    OpenAction = () => { if (new ClientEditWindow(c).ShowDialog() == true) { } }
                });

        foreach (var v in db.Vendors.ToList())
            if (Matches(v.Name) || Matches(v.Contact) || Matches(v.Email))
                Results.Add(new SearchResultRow
                {
                    TypeLabel = "Vendor",
                    Title = v.Name,
                    Detail = v.Contact,
                    OpenAction = () => { if (new VendorEditWindow(v).ShowDialog() == true) { } }
                });

        foreach (var d in db.Documents.ToList())
            if (Matches(d.CustomerName) || Matches(d.Job) || Matches(d.Number.ToString()))
            {
                var docType = d.Type;
                var docId = d.Id;
                Results.Add(new SearchResultRow
                {
                    TypeLabel = docType == DocType.Invoice ? "Invoice" : "Estimate",
                    Title = $"{d.NumberLabel} - {d.CustomerName}",
                    Detail = d.Job,
                    OpenAction = () => new DocumentEditWindow(docType, docId).ShowDialog()
                });
            }

        foreach (var w in db.WorkOrders.ToList())
            if (Matches(w.Job) || Matches(w.Description) || Matches(w.Number.ToString()))
            {
                var woId = w.Id;
                Results.Add(new SearchResultRow
                {
                    TypeLabel = "Work Order",
                    Title = $"WO:{w.Number} - {w.Job}",
                    Detail = w.Description,
                    OpenAction = () => new WorkOrderEditWindow(woId, null).ShowDialog()
                });
            }

        foreach (var p in db.Projects.ToList())
            if (Matches(p.Name))
            {
                var projId = p.Id;
                Results.Add(new SearchResultRow
                {
                    TypeLabel = "Project",
                    Title = p.Name,
                    Detail = "",
                    OpenAction = () => new ProjectEditWindow(projId).ShowDialog()
                });
            }

        foreach (var p in db.Parts.ToList())
            if (Matches(p.PartNumber) || Matches(p.Name) || Matches(p.Description))
            {
                var partId = p.Id;
                Results.Add(new SearchResultRow
                {
                    TypeLabel = "Part",
                    Title = p.ToString(),
                    Detail = p.Description,
                    OpenAction = () => new PartEditWindow(partId).ShowDialog()
                });
            }

        foreach (var h in db.HouseParts.ToList())
            if (Matches(h.PartNumber) || Matches(h.Name) || Matches(h.Description))
            {
                var hpId = h.Id;
                Results.Add(new SearchResultRow
                {
                    TypeLabel = "House Part",
                    Title = string.IsNullOrWhiteSpace(h.PartNumber) ? h.Name : $"{h.PartNumber} - {h.Name}",
                    Detail = h.Description,
                    OpenAction = () => new HousePartEditWindow(hpId).ShowDialog()
                });
            }

        foreach (var e in db.Employees.ToList())
            if (Matches(e.Name) || Matches(e.Email))
                Results.Add(new SearchResultRow
                {
                    TypeLabel = "Employee",
                    Title = e.Name,
                    Detail = e.Email,
                    OpenAction = () => { if (new EmployeeEditWindow(e).ShowDialog() == true) { } }
                });

        foreach (var ex in db.Expenses.ToList())
            if (Matches(ex.Description) || Matches(ex.VendorName))
                Results.Add(new SearchResultRow
                {
                    TypeLabel = "Expense",
                    Title = ex.Description,
                    Detail = $"{ex.VendorName} - {ex.Amount:C}",
                    OpenAction = () => { if (new ExpenseEditWindow(ex).ShowDialog() == true) { } }
                });
    }
}
