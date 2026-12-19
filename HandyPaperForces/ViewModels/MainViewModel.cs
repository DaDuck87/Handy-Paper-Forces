using System.Windows;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using HandyPaperForces.Views;

namespace HandyPaperForces.ViewModels;

public class MainViewModel : ViewModelBase
{
    private object? _currentView;
    public object? CurrentView
    {
        get => _currentView;
        set => Set(ref _currentView, value);
    }

    private string _activeNav = "clients";
    public string ActiveNav { get => _activeNav; set => Set(ref _activeNav, value); }

    public RelayCommand ShowClientsCommand { get; }
    public RelayCommand ShowInvoicesCommand { get; }
    public RelayCommand ShowEstimatesCommand { get; }
    public RelayCommand ShowWorkOrdersCommand { get; }
    public RelayCommand ShowProjectsCommand { get; }
    public RelayCommand ShowVendorsCommand { get; }
    public RelayCommand ShowPartsCommand { get; }
    public RelayCommand ShowHousePartsCommand { get; }
    public RelayCommand ShowPurchaseOrdersCommand { get; }
    public RelayCommand ShowComponentsCommand { get; }
    public RelayCommand ShowTimeEstimatesCommand { get; }
    public RelayCommand ShowSettingsCommand { get; }
    public RelayCommand RunRecurringCommand { get; }

    public MainViewModel()
    {
        ShowClientsCommand = new RelayCommand(ShowClients);
        ShowInvoicesCommand = new RelayCommand(ShowInvoices);
        ShowEstimatesCommand = new RelayCommand(ShowEstimates);
        ShowWorkOrdersCommand = new RelayCommand(ShowWorkOrders);
        ShowProjectsCommand = new RelayCommand(ShowProjects);
        ShowVendorsCommand = new RelayCommand(ShowVendors);
        ShowPartsCommand = new RelayCommand(ShowParts);
        ShowHousePartsCommand = new RelayCommand(ShowHouseParts);
        ShowPurchaseOrdersCommand = new RelayCommand(ShowPurchaseOrders);
        ShowComponentsCommand = new RelayCommand(ShowComponents);
        ShowTimeEstimatesCommand = new RelayCommand(ShowTimeEstimates);
        ShowSettingsCommand = new RelayCommand(ShowSettings);
        RunRecurringCommand = new RelayCommand(RunRecurring);
        ShowClients();
    }

    private void ShowSettings()
    {
        var win = new SettingsWindow { Owner = Application.Current.MainWindow };
        win.ShowDialog();
    }

    private void RunRecurring()
    {
        var created = RecurringInvoiceService.GenerateDueInvoices();
        MessageBox.Show(
            created == 0
                ? "No recurring invoices are due right now."
                : $"Generated {created} new invoice(s) from recurring templates.",
            "Recurring invoices",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        // Refresh the current list if it happens to be the invoices list.
        if (ActiveNav == "invoices") ShowInvoices();
    }

    private void ShowClients()
    {
        ActiveNav = "clients";
        CurrentView = new ClientsView();
    }

    private void ShowInvoices()
    {
        ActiveNav = "invoices";
        CurrentView = new DocumentListView(DocType.Invoice);
    }

    private void ShowEstimates()
    {
        ActiveNav = "estimates";
        CurrentView = new DocumentListView(DocType.Estimate);
    }

    private void ShowWorkOrders()
    {
        ActiveNav = "workorders";
        CurrentView = new WorkOrdersView();
    }

    private void ShowProjects()
    {
        ActiveNav = "projects";
        CurrentView = new ProjectsView();
    }

    private void ShowVendors()
    {
        ActiveNav = "vendors";
        CurrentView = new VendorsView();
    }

    private void ShowParts()
    {
        ActiveNav = "parts";
        CurrentView = new PartsView();
    }

    private void ShowHouseParts()
    {
        ActiveNav = "houseparts";
        CurrentView = new HousePartsView();
    }

    private void ShowPurchaseOrders()
    {
        ActiveNav = "purchaseorders";
        CurrentView = new PurchaseOrdersView();
    }

    private void ShowComponents()
    {
        ActiveNav = "components";
        CurrentView = new FabricationComponentsView();
    }

    private void ShowTimeEstimates()
    {
        ActiveNav = "timeestimates";
        CurrentView = new TimeEstimatesView();
    }
}
