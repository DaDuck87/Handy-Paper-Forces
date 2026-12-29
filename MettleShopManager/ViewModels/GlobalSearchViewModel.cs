using System;
using MettleShopManager.Services;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;

namespace MettleShopManager.ViewModels;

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
        foreach (var h in SearchService.Find(SearchText, Services.PageAccess.CanOpenRecord))
        {
            var hit = h;
            Action open = hit.Record switch
            {
                Client c => () => new ClientEditWindow(c).ShowRecord(),
                Vendor v => () => new VendorEditWindow(v).ShowRecord(),
                Document d => () => new DocumentEditWindow(d.Type, d.Id).ShowRecord(),
                WorkOrder w => () => new WorkOrderEditWindow(w.Id, null).ShowRecord(),
                Project p => () => new ProjectEditWindow(p.Id).ShowRecord(),
                PurchaseOrder o => () => new PurchaseOrderEditWindow(o.Id).ShowRecord(),
                Rfq q => () => new RfqEditWindow(q.Id).ShowRecord(),
                Rfi r => () => new RfiEditWindow(r).ShowRecord(),
                ChangeOrder c => () => new ChangeOrderEditWindow(c.Id).ShowRecord(),
                Part pt => () => new PartEditWindow(pt.Id).ShowRecord(),
                HousePart hp => () => new HousePartEditWindow(hp.Id).ShowRecord(),
                Employee e => () => new EmployeeEditWindow(e).ShowRecord(),
                Expense x => () => new ExpenseEditWindow(x).ShowRecord(),
                _ => () => { },
            };
            Results.Add(new SearchResultRow { TypeLabel = hit.Kind, Title = hit.Title, Detail = hit.Detail, OpenAction = open });
        }
    }
}
