using HandyPaperForces.Models;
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

    public MainViewModel()
    {
        ShowClientsCommand = new RelayCommand(ShowClients);
        ShowInvoicesCommand = new RelayCommand(ShowInvoices);
        ShowEstimatesCommand = new RelayCommand(ShowEstimates);
        ShowClients();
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
}
