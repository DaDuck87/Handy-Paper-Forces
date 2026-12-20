using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using HandyPaperForces.Views;

namespace HandyPaperForces.ViewModels;

public class MainViewModel : ViewModelBase
{
    private object? _currentView;
    private readonly System.Collections.Generic.Stack<(object View, string Nav)> _history = new();
    private bool _goingBack;
    public object? CurrentView
    {
        get => _currentView;
        set
        {
            if (!_goingBack && _currentView != null && value != null && !ReferenceEquals(value, _currentView))
            {
                _history.Push((_currentView, _lastNav));
                if (_history.Count > 30) { var keep = _history.Take(30).Reverse().ToList(); _history.Clear(); foreach (var k in keep) _history.Push(k); }
            }
            Set(ref _currentView, value);
            _lastNav = ActiveNav;
            BackCommand?.RaiseCanExecuteChanged();
        }
    }
    private string _lastNav = "dashboard";

    /// <summary>Back button: returns to the previous page.</summary>
    private void GoBack()
    {
        if (_history.Count == 0) return;
        var (view, nav) = _history.Pop();
        _goingBack = true;
        ActiveNav = nav;
        CurrentView = view;
        _goingBack = false;
    }

    private string _activeNav = "dashboard";
    public string ActiveNav { get => _activeNav; set => Set(ref _activeNav, value); }

    public bool IsAdmin => CurrentSession.IsAdmin;
    public string LoggedInAs => CurrentSession.CurrentUser == null ? "" : $"Logged in as {CurrentSession.CurrentUser.Username}";

    private string _companyName = "Handy Force LLC";
    public string CompanyName { get => _companyName; set => Set(ref _companyName, value); }

    public RelayCommand SignOutCommand { get; }

    public RelayCommand ShowDashboardCommand { get; }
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
    public RelayCommand ShowExpensesCommand { get; }
    public RelayCommand ShowARAgingCommand { get; }
    public RelayCommand ShowReport1099Command { get; }
    public RelayCommand ShowEmployeesCommand { get; }
    public RelayCommand ShowTimeClockCommand { get; }
    public RelayCommand ShowMileageCommand { get; }
    public RelayCommand ShowPayrollRunsCommand { get; }
    public RelayCommand ShowUsersCommand { get; }
    public RelayCommand ShowDataSettingsCommand { get; }
    public RelayCommand ShowJobProfitCommand { get; }
    public RelayCommand ShowAccountantReportCommand { get; }
    public RelayCommand ShowGlobalSearchCommand { get; }
    public RelayCommand ShowSettingsCommand { get; }
    public RelayCommand RunRecurringCommand { get; }
    public RelayCommand ShowCalendarCommand { get; }
    public RelayCommand ShowScheduleCommand { get; }
    public RelayCommand ShowStockCommand { get; }
    public RelayCommand BackCommand { get; }
    public RelayCommand ShowFinanceOverviewCommand { get; }
    public RelayCommand ShowReportsCommand { get; }
    public RelayCommand ShowAssembliesCommand { get; }
    public RelayCommand ShowSystemTypesCommand { get; }
    public RelayCommand ShowRfqsCommand { get; }
    public RelayCommand ShowRfisCommand { get; }
    public RelayCommand ShowReservationsCommand { get; }

    public MainViewModel()
    {
        try
        {
            using var db = new AppDbContext();
            var co = db.Companies.FirstOrDefault();
            if (co != null && !string.IsNullOrWhiteSpace(co.Name)) CompanyName = co.Name;
        }
        catch { /* best-effort; keep the default name */ }

        SignOutCommand = new RelayCommand(SignOut);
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
        ShowExpensesCommand = new RelayCommand(ShowExpenses);
        ShowARAgingCommand = new RelayCommand(ShowARAging);
        ShowReport1099Command = new RelayCommand(ShowReport1099);
        ShowEmployeesCommand = new RelayCommand(ShowEmployees);
        ShowTimeClockCommand = new RelayCommand(ShowTimeClock);
        ShowMileageCommand = new RelayCommand(ShowMileage);
        ShowPayrollRunsCommand = new RelayCommand(ShowPayrollRuns);
        ShowUsersCommand = new RelayCommand(ShowUsers);
        ShowDataSettingsCommand = new RelayCommand(ShowDataSettings);
        ShowJobProfitCommand = new RelayCommand(ShowJobProfit);
        ShowAccountantReportCommand = new RelayCommand(ShowAccountantReport);
        ShowGlobalSearchCommand = new RelayCommand(ShowGlobalSearch);
        ShowDashboardCommand = new RelayCommand(ShowDashboard);
        ShowSettingsCommand = new RelayCommand(ShowSettings);
        RunRecurringCommand = new RelayCommand(RunRecurring);
        ShowSystemTypesCommand = new RelayCommand(() => { ActiveNav = "systemtypes"; CurrentView = new SystemTypesView(); });
        ShowAssembliesCommand = new RelayCommand(() => { ActiveNav = "assemblies"; CurrentView = new AssembliesView(); });
        ShowFinanceOverviewCommand = new RelayCommand(() => { ActiveNav = "financeoverview"; CurrentView = new FinancialOverviewView(); });
        ShowReportsCommand = new RelayCommand(() => { ActiveNav = "reports"; CurrentView = new ReportsView(); });
        ShowStockCommand = new RelayCommand(() => { ActiveNav = "stock"; CurrentView = new StockView(); });
        BackCommand = new RelayCommand(GoBack, () => _history.Count > 0);
        ShowScheduleCommand = new RelayCommand(() => { ActiveNav = "schedule"; CurrentView = new AllProjectsGanttView(); });
        ShowCalendarCommand = new RelayCommand(() => { ActiveNav = "calendar"; CurrentView = new CalendarView(); });
        ShowRfqsCommand = new RelayCommand(() => { ActiveNav = "rfqs"; CurrentView = new RfqsView(); });
        ShowRfisCommand = new RelayCommand(() => { ActiveNav = "rfis"; CurrentView = new RfisView(); });
        ShowReservationsCommand = new RelayCommand(() => { ActiveNav = "reservations"; CurrentView = new ReservationsView(); });
        ShowDashboard();
    }

    private void ShowDashboard()
    {
        ActiveNav = "dashboard";
        CurrentView = new DashboardView();
    }

    private void ShowUsers()
    {
        ActiveNav = "users";
        CurrentView = new UsersView();
    }

    private void ShowDataSettings()
    {
        var win = new SettingsWindow(SettingsWindow.DataTab) { Owner = Application.Current.MainWindow };
        win.ShowDialog();
    }

    private void ShowJobProfit()
    {
        ActiveNav = "jobprofit";
        CurrentView = new JobProfitView();
    }

    private void ShowAccountantReport()
    {
        ActiveNav = "accountantreport";
        CurrentView = new AccountantReportView();
    }

    private void ShowGlobalSearch()
    {
        ActiveNav = "search";
        CurrentView = new GlobalSearchView();
    }

    private void ShowSettings()
    {
        var win = new SettingsWindow { Owner = Application.Current.MainWindow };
        win.ShowDialog();
        try
        {
            using var db = new AppDbContext();
            var co = db.Companies.FirstOrDefault();
            if (co != null && !string.IsNullOrWhiteSpace(co.Name)) CompanyName = co.Name;
        }
        catch { }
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

    private void ShowExpenses()
    {
        ActiveNav = "expenses";
        CurrentView = new ExpensesView();
    }

    private void ShowARAging()
    {
        ActiveNav = "araging";
        CurrentView = new ARAgingView();
    }

    private void ShowReport1099()
    {
        ActiveNav = "report1099";
        CurrentView = new Report1099View();
    }

    private void ShowEmployees()
    {
        ActiveNav = "employees";
        CurrentView = new EmployeesView();
    }

    private void ShowTimeClock()
    {
        ActiveNav = "timeclock";
        CurrentView = new TimeClockView();
    }

    private void ShowMileage()
    {
        ActiveNav = "mileage";
        CurrentView = new MileageView();
    }

    private void ShowPayrollRuns()
    {
        ActiveNav = "payrollruns";
        CurrentView = new PayrollRunsView();
    }

    private void SignOut()
    {
        var current = Application.Current.MainWindow;

        CurrentSession.CurrentUser = null;
        AppConfig.ClearRememberedUser(); // signing out always forgets "keep me logged in"

        var login = new LoginWindow();
        if (login.ShowDialog() != true || login.LoggedInUser == null)
        {
            Application.Current.Shutdown();
            return;
        }

        CurrentSession.CurrentUser = login.LoggedInUser;
        AppDbContext.CurrentUserName = login.LoggedInUser.Username;

        var next = new MainWindow();
        Application.Current.MainWindow = next;
        next.Show();
        current?.Close();
    }
}
