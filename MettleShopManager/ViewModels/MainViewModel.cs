using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.Views;

namespace MettleShopManager.ViewModels;

public class MainViewModel : ViewModelBase
{
    private object? _currentView;
    private readonly System.Collections.Generic.Stack<(object View, string Nav)> _history = new();
    private readonly System.Collections.Generic.Stack<(object View, string Nav)> _forward = new();
    private bool _goingBack;
    public object? CurrentView
    {
        get => _currentView;
        set
        {
            // A page the signed-in person's role can't open isn't shown (menus hide it too; this is the gate).
            if (value != null && value is not CategoryHubView && !PageAccess.CanOpen(_activePage))
            {
                var page = _activePage;
                MessageBox.Show("Your role doesn't include this page. An Admin can add it under Team > Roles.", "No access", MessageBoxButton.OK, MessageBoxImage.Information);
                _activePage = _lastNav;
                Set(ref _activeNav, SectionOf.TryGetValue(_lastNav, out var back) ? back : _lastNav, nameof(ActiveNav));
                return;
            }
            if (!_goingBack && _currentView != null && value != null && !ReferenceEquals(value, _currentView))
            {
                _history.Push((_currentView, _lastNav));
                if (_history.Count > 30) { var keep = _history.Take(30).Reverse().ToList(); _history.Clear(); foreach (var k in keep) _history.Push(k); }
                _forward.Clear();   // going somewhere new ends the forward trail, like a browser
            }
            Set(ref _currentView, value);
            _lastNav = ActiveNav;
            BackCommand?.RaiseCanExecuteChanged();
            ForwardCommand?.RaiseCanExecuteChanged();
        }
    }
    private string _lastNav = "dashboard";

    /// <summary>Back button: returns to the previous page.</summary>
    private void GoBack()
    {
        if (_history.Count == 0) return;
        if (_currentView != null) _forward.Push((_currentView, _lastNav));
        var (view, nav) = _history.Pop();
        Show(view, nav);
    }

    /// <summary>Forward (mouse forward button / Alt+Right): returns to the page you came back from.</summary>
    private void GoForward()
    {
        if (_forward.Count == 0) return;
        if (_currentView != null) _history.Push((_currentView, _lastNav));
        var (view, nav) = _forward.Pop();
        Show(view, nav);
    }

    private void Show(object view, string nav)
    {
        // Rebuild the page so it shows current data (it may have changed since you left it).
        if (view is not CategoryHubView && view.GetType().GetConstructor(System.Type.EmptyTypes) != null)
        {
            try { view = System.Activator.CreateInstance(view.GetType())!; } catch { /* fall back to the page as it was */ }
        }
        _goingBack = true;
        if (view is CategoryHubView) ShowSection(nav);   // tiles and lists as they are now
        else { ActiveNav = nav; CurrentView = view; }
        _goingBack = false;
    }

    private string _activeNav = "dashboard";
    public string ActiveNav { get => _activeNav; set { _activePage = value; Set(ref _activeNav, SectionOf.TryGetValue(value, out var sec) ? sec : value); } }
    /// <summary>The page itself ("invoices"); ActiveNav holds its sidebar section ("sales").</summary>
    private string _activePage = "dashboard";

    /// <summary>Every page belongs to one sidebar section; the sidebar only shows sections.</summary>
    private static readonly System.Collections.Generic.Dictionary<string, string> SectionOf = new()
    {
        ["clients"] = "sales", ["estimates"] = "sales", ["invoices"] = "sales", ["documents"] = "sales", ["recurring"] = "sales", ["changeorders"] = "sales", ["rfqs"] = "sales", ["rfis"] = "sales",
        ["projects"] = "jobs", ["schedule"] = "jobs", ["workorders"] = "jobs", ["calendar"] = "jobs",
        ["vendors"] = "purchasing", ["purchaseorders"] = "purchasing", ["parts"] = "purchasing", ["houseparts"] = "purchasing",
        ["stock"] = "purchasing", ["reservations"] = "purchasing",
        ["components"] = "manufacturing", ["assemblies"] = "manufacturing", ["systemtypes"] = "manufacturing", ["timeestimates"] = "manufacturing",
        ["financeoverview"] = "financial", ["expenses"] = "financial", ["araging"] = "financial", ["payrollruns"] = "financial", ["timeapprovals"] = "financial",
        ["mileage"] = "financial", ["report1099"] = "financial", ["jobprofit"] = "financial", ["reports"] = "financial", ["accountantreport"] = "financial",
        ["employees"] = "team", ["users"] = "team", ["roles"] = "team",
    };

    public RelayCommand ShowSectionCommand { get; private set; } = null!;

    private void ShowSection(object? key)
    {
        var k = key as string ?? "";
        (string title, string blurb, HubItem[] items) = k switch
        {
            "sales" => ("Sales & Clients", "Customers, quotes and billing.", new[]
            {
                new HubItem("Clients", "Customer list, details, statements and receivables.", ShowClientsCommand, Page: "clients"),
                new HubItem("Estimates", "Quotes for customers; convert to invoices or projects.", ShowEstimatesCommand, Page: "estimates"),
                new HubItem("Invoices", "Bill customers, record payments, overdue reminders.", ShowInvoicesCommand, Page: "invoices"),
                new HubItem("Documents (all folders)", PageAccess.CanOpenRecord("Invoice") ? "Every invoice, estimate, project form and work order, filed by client and project." : "Every estimate, project form and work order, filed by client and project.", ShowDocumentsFolderCommand, Page: "documents"),
                new HubItem("Recurring invoices", "Invoices that repeat: how often, next date, stop or restart.", ShowRecurringCommand, Page: "recurring"),
                new HubItem("Change Orders", "Extra work on a project: price it, record the customer's approval, add it to the contract.", ShowChangeOrdersCommand, Page: "changeorders"),
                new HubItem("RFQs", "Requests for quotes sent to vendors.", ShowRfqsCommand, Page: "rfqs"),
                new HubItem("RFIs", "Requests for information and their answers.", ShowRfisCommand, Page: "rfis"),
            }),
            "jobs" => ("Projects & Work", "Jobs, schedules and field work.", new[]
            {
                new HubItem("Projects", "Estimate sheet, contract and stage billing, tasks, Gantt, financials and crew time.", ShowProjectsCommand, Page: "projects"),
                new HubItem("Schedule (all projects)", "Every project's tasks on one Gantt chart.", ShowScheduleCommand, Page: "schedule"),
                new HubItem("Work Orders", "Field and shop work orders with tasks, photos and signatures.", ShowWorkOrdersCommand, Page: "workorders"),
                new HubItem("Calendar", "Scheduled work orders, tasks and due dates by month.", ShowCalendarCommand, Page: "calendar"),
            }),
            "purchasing" => ("Purchasing & Inventory", "Vendors, purchase orders and stock.", new[]
            {
                new HubItem("Vendors", "Suppliers, terms, on-time delivery and what you owe.", ShowVendorsCommand, Page: "vendors"),
                new HubItem("Purchase Orders", "Order, receive into stock and pay vendors.", ShowPurchaseOrdersCommand, Page: "purchaseorders"),
                new HubItem("Parts", "Bought and outsourced parts, costs and documents.", ShowPartsCommand, Page: "parts"),
                new HubItem("House Parts", "Parts made in-house: bills of materials and make orders.", ShowHousePartsCommand, Page: "houseparts"),
                new HubItem("Inventory", "Stock by location, value, reorder suggestions, history.", ShowStockCommand, Page: "stock"),
                new HubItem("Reservations", "Parts set aside for jobs.", ShowReservationsCommand, Page: "reservations"),
            }),
            "manufacturing" => ("Manufacturing", "Systems, assemblies and labor estimates.", new[]
            {
                new HubItem("Components", "Building blocks used in assemblies.", ShowComponentsCommand, Page: "components"),
                new HubItem("Assemblies", "Components and tasks that flow into projects.", ShowAssembliesCommand, Page: "assemblies"),
                new HubItem("System Types", "Preloaded systems (Perfect Fit, Signature...) for estimates.", ShowSystemTypesCommand, Page: "systemtypes"),
                new HubItem("Time Estimates", "Labor hour estimates with the system calculator.", ShowTimeEstimatesCommand, Page: "timeestimates"),
            }),
            "financial" => ("Financial", "Money in, money out, payroll and reports.", new[]
            {
                new HubItem("Expenses", "Receipts and costs, billable to invoices and projects.", ShowExpensesCommand, Page: "expenses"),
                new HubItem("AR Aging", "Who owes you and how late.", ShowARAgingCommand, Page: "araging"),
                new HubItem("Payroll Runs", "Pay periods, withholding and net pay.", ShowPayrollRunsCommand, Page: "payrollruns"),
                new HubItem("Time Approvals" + WaitingBadge(), "Approve or reject changes managers made to recorded time.", ShowTimeApprovalsCommand, Page: "timeapprovals"),
                new HubItem("Mileage", "Business miles and deduction by month.", ShowMileageCommand, Page: "mileage"),
                new HubItem("Job Profit", "Billed vs. cost for each job.", ShowJobProfitCommand, Page: "jobprofit"),
                new HubItem("Reports", "Business reports with CSV and PDF.", ShowReportsCommand, Page: "reports"),
                new HubItem("Accountant Report", "Year-end package for your accountant.", ShowAccountantReportCommand, Page: "accountantreport"),
                new HubItem("1099 Report", "Contractors paid $600 or more ($2,000 from 2026).", ShowReport1099Command, Page: "report1099"),
            }),
            "team" => ("Team", "Employees, time and user accounts.", new[]
            {
                new HubItem("Employees", "Staff details, pay rates and emergency contacts.", ShowEmployeesCommand, Page: "employees"),
                new HubItem("Time Clock", PageAccess.CanManageTime ? "Clock in and out on jobs; everyone's hours." : "Clock in and out on jobs; your own hours.", ShowTimeClockCommand, Page: "timeclock"),
                new HubItem("Users", "Who can sign in to the program.", ShowUsersCommand, AdminOnly: true),
                new HubItem("Roles", "Name roles and choose which pages each one can open.", ShowRolesCommand, AdminOnly: true),
            }),
            "settings" => ("Settings", "Company setup, backups and maintenance.", new[]
            {
                new HubItem("Settings", IsAdmin ? "Company info, rates, shop hours, theme, price list, activity log." : "Theme and auto-lock on this computer.", ShowSettingsCommand, Page: "settings"),
                new HubItem("Data & Backup", "Back up, restore and trash.", ShowDataSettingsCommand, AdminOnly: true),
                new HubItem("Generate due recurring", "Create any repeating invoices that are due.", RunRecurringCommand, Page: "invoices"),
                new HubItem("About", "Version, data folder and backup folder.", new RelayCommand(() => DiagnosticsService.About(Application.Current.MainWindow))),
                new HubItem("Export diagnostics", "Save a troubleshooting file: version, folders, record counts and the recent error log.", new RelayCommand(() => DiagnosticsService.Export(Application.Current.MainWindow))),
                new HubItem("Open logs folder", "Show the error log in File Explorer.", new RelayCommand(DiagnosticsService.OpenLogsFolder)),
            }),
            _ => ("", "", System.Array.Empty<HubItem>()),
        };
        if (items.Length == 0) return;
        HubAction[]? actions = k switch
        {
            "sales" => new[]
            {
                new HubAction("+ Estimate", NewEstimateCommand, Accent: true, Page: "estimates"),
                new HubAction("+ Invoice", NewInvoiceCommand, Accent: true, Page: "invoices"),
                new HubAction("+ Client", NewClientCommand, Page: "clients"),
            },
            "jobs" => new[]
            {
                new HubAction("+ Project", NewProjectCommand, Accent: true, Page: "projects"),
                new HubAction("+ Work Order", NewWorkOrderCommand, Page: "workorders"),
            },
            "team" => new[] { new HubAction("+ Employee", NewEmployeeCommand, Accent: true, AdminOnly: true) },
            _ => null,
        };
        ActiveNav = k;
        // Under the tiles: what's open in that section.
        UIElement? below = k switch
        {
            "jobs" => new InHouseList(),
            "sales" when PageAccess.CanOpen("estimates") => new OpenEstimatesList(),
            "manufacturing" => new RecentManufacturingList(),
            "purchasing" when PageAccess.CanOpen("parts") || PageAccess.CanOpen("stock") => new LowStockList(),
            "team" => TeamLists(),
            "financial" when PageAccess.CanOpen("financeoverview") => Unscrolled(new FinancialOverviewView()),
            _ => null,
        };
        CurrentView = new CategoryHubView(title, title, blurb, items, IsAdmin, below, actions);
    }

    /// <summary>" (3)" when that many time changes wait for approval.</summary>
    private static string WaitingBadge()
    {
        if (!PageAccess.CanApproveTime) return "";
        var n = TimeChangeService.WaitingCount();
        return n == 0 ? "" : $" ({n})";
    }

    /// <summary>A page shown under a section's tiles scrolls with the section page, not on its own.</summary>
    private static System.Windows.Controls.UserControl Unscrolled(System.Windows.Controls.UserControl page)
    {
        if (page.Content is System.Windows.Controls.ScrollViewer sv && sv.Content is UIElement inner)
        {
            sv.Content = null;
            page.Content = inner;
        }
        return page;
    }

    /// <summary>Team page lists: who's clocked in (if the role may see it), then the company contacts.</summary>
    private static UIElement TeamLists()
    {
        var panel = new System.Windows.Controls.StackPanel();
        panel.Children.Add(new MySupervisorCard());
        if (PageAccess.CanManageTime) panel.Children.Add(new ClockedInList());
        panel.Children.Add(new ContactList());
        return panel;
    }

    public bool IsAdmin => CurrentSession.IsAdmin;

    // Admin: "View as" another role, to see the program the way that role does.
    public bool CanViewAs => CurrentSession.RealIsAdmin;
    public System.Collections.Generic.List<string> ViewAsRoles { get; } = new();
    public string SelectedViewAs
    {
        get => CurrentSession.ViewAsRole ?? "Admin (my view)";
        set
        {
            var role = value == "Admin (my view)" ? null : value;
            if (role == CurrentSession.ViewAsRole) return;
            CurrentSession.SetViewAs(role);
            _history.Clear(); _forward.Clear();
            OnPropertyChanged(string.Empty);   // sidebar, buttons and banner follow the role
            ShowDashboard();
        }
    }
    public bool IsViewingAs => CurrentSession.ViewAsRole != null;
    public string ViewingAsText => CurrentSession.ViewAsRole is string r ? $"Viewing the program as {r}. Pages, the sidebar, the dashboard and buttons are what {r} sees." : "";
    public RelayCommand StopViewAsCommand => new(() => SelectedViewAs = "Admin (my view)");
    // Sidebar sections show only when the role can open at least one page in them.
    public bool CanSales => PageAccess.CanSeeSection("sales");
    public bool CanJobs => PageAccess.CanSeeSection("jobs");
    public bool CanPurchasing => PageAccess.CanSeeSection("purchasing");
    public bool CanManufacturing => PageAccess.CanSeeSection("manufacturing");
    public bool CanFinancial => PageAccess.CanSeeSection("financial");
    public bool CanTeam => PageAccess.CanSeeSection("team");
    public bool CanSearch => PageAccess.CanOpen("search");
    public bool CanTimeClock => PageAccess.CanOpen("timeclock");
    public string LoggedInAs => CurrentSession.CurrentUser == null ? "" : $"Logged in as {CurrentSession.CurrentUser.Username}";

    private string _companyName = "";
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
    public RelayCommand ShowTimeApprovalsCommand { get; }
    public RelayCommand ShowUsersCommand { get; }
    public RelayCommand ShowRolesCommand { get; }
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
    public RelayCommand ForwardCommand { get; }
    public RelayCommand ShowFinanceOverviewCommand { get; }
    public RelayCommand ShowReportsCommand { get; }
    public RelayCommand ShowAssembliesCommand { get; }
    public RelayCommand ShowSystemTypesCommand { get; }
    public RelayCommand ShowRfqsCommand { get; }
    public RelayCommand ShowRfisCommand { get; }
    public RelayCommand ShowChangeOrdersCommand { get; }
    public RelayCommand ShowReservationsCommand { get; }
    public RelayCommand ShowDocumentsFolderCommand { get; }
    public RelayCommand ShowRecurringCommand { get; }

    // Quick actions (the old app's left-column "+ Estimate / + Project / ..." bar).
    public RelayCommand NewEstimateCommand { get; }
    public RelayCommand NewInvoiceCommand { get; }
    public RelayCommand NewWorkOrderCommand { get; }
    public RelayCommand NewProjectCommand { get; }
    public RelayCommand NewClientCommand { get; }
    public RelayCommand NewEmployeeCommand { get; }

    /// <summary>The page being shown ("invoices", "projects"...), for page-aware shortcuts like Ctrl+N.</summary>
    public string ActivePage => _activePage;

    private void OpenAndRefresh(Window w)
    {
        w.Owner = Application.Current.MainWindow;
        w.ShowDialog();
        RefreshCurrent();
    }

    /// <summary>Rebuilds the page on screen so it shows what was just added.</summary>
    public void RefreshCurrent()
    {
        if (_currentView is CategoryHubView || _currentView == null) return;
        if (_currentView.GetType().GetConstructor(System.Type.EmptyTypes) is null)
        {
            if (_activePage == "invoices") { _goingBack = true; ShowInvoices(); _goingBack = false; }
            else if (_activePage == "estimates") { _goingBack = true; ShowEstimates(); _goingBack = false; }
            return;
        }
        try { _goingBack = true; CurrentView = System.Activator.CreateInstance(_currentView.GetType()); }
        catch { }
        finally { _goingBack = false; }
    }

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
        ShowTimeApprovalsCommand = new RelayCommand(() => { ActiveNav = "timeapprovals"; CurrentView = new TimeApprovalsView(); });
        ShowUsersCommand = new RelayCommand(ShowUsers);
        ShowRolesCommand = new RelayCommand(() => { if (!CurrentSession.RequireAdmin("manage roles")) return; ActiveNav = "roles"; CurrentView = new RolesView(); });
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
        ShowSectionCommand = new RelayCommand(o => ShowSection(o));
        ShowStockCommand = new RelayCommand(() => { ActiveNav = "stock"; CurrentView = new StockView(); });
        BackCommand = new RelayCommand(GoBack, () => _history.Count > 0);
        ForwardCommand = new RelayCommand(GoForward, () => _forward.Count > 0);
        ShowScheduleCommand = new RelayCommand(() => { ActiveNav = "schedule"; CurrentView = new AllProjectsGanttView(); });
        ShowCalendarCommand = new RelayCommand(() => { ActiveNav = "calendar"; CurrentView = new CalendarView(); });
        ShowRfqsCommand = new RelayCommand(() => { ActiveNav = "rfqs"; CurrentView = new RfqsView(); });
        ShowChangeOrdersCommand = new RelayCommand(() => { ActiveNav = "changeorders"; CurrentView = new ChangeOrdersView(); });
        ShowRfisCommand = new RelayCommand(() => { ActiveNav = "rfis"; CurrentView = new RfisView(); });
        ShowReservationsCommand = new RelayCommand(() => { ActiveNav = "reservations"; CurrentView = new ReservationsView(); });
        ShowDocumentsFolderCommand = new RelayCommand(() => { ActiveNav = "documents"; CurrentView = new DocumentsFolderView(); });
        ShowRecurringCommand = new RelayCommand(() => { ActiveNav = "recurring"; CurrentView = new RecurringInvoicesView(); });
        NewEstimateCommand = new RelayCommand(() => { if (Gate("estimates")) OpenAndRefresh(new DocumentEditWindow(DocType.Estimate, null)); });
        NewInvoiceCommand = new RelayCommand(() => { if (Gate("invoices")) OpenAndRefresh(new DocumentEditWindow(DocType.Invoice, null)); });
        NewWorkOrderCommand = new RelayCommand(() => { if (Gate("workorders")) OpenAndRefresh(new WorkOrderEditWindow(null, null)); });
        NewProjectCommand = new RelayCommand(() => { if (Gate("projects")) OpenAndRefresh(new ProjectEditWindow(null)); });
        NewClientCommand = new RelayCommand(() => { if (Gate("clients")) OpenAndRefresh(new ClientEditWindow(new Client())); });
        NewEmployeeCommand = new RelayCommand(() => { if (Gate("employees")) OpenAndRefresh(new EmployeeEditWindow(new Employee())); });
        if (CurrentSession.RealIsAdmin)
        {
            ViewAsRoles.Add("Admin (my view)");
            foreach (var r in PageAccess.RoleNames()) if (r != "Admin") ViewAsRoles.Add(r);
        }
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
        if (!Gate("search")) return;
        ActiveNav = "search";
        CurrentView = new GlobalSearchView();
    }

    /// <summary>True if the role may open this page; otherwise says so.</summary>
    private static bool Gate(string page)
    {
        if (PageAccess.CanOpen(page)) return true;
        MessageBox.Show("Your role doesn't include this page. An Admin can add it under Team > Roles.", "No access", MessageBoxButton.OK, MessageBoxImage.Information);
        return false;
    }

    private void ShowSettings()
    {
        if (!Gate("settings")) return;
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
        if (_activePage == "invoices") ShowInvoices();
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
        RememberedSignInService.Forget(); // signing out always forgets "keep me logged in"

        // Don't leave the signed-out user's screen showing behind the sign-in window.
        current?.Hide();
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
