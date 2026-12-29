using System.Collections.ObjectModel;
using MettleShopManager.Services;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;

namespace MettleShopManager.ViewModels;

public class EmployeesViewModel : ViewModelBase
{
    public ObservableCollection<Employee> Employees { get; } = new();

    private Employee? _selected;
    public Employee? Selected
    {
        get => _selected;
        set => Set(ref _selected, value);
    }

    public RelayCommand ViewCommand { get; }
    public RelayCommand ImportCommand { get; }
    public RelayCommand TemplateCommand { get; }
    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public EmployeesViewModel()
    {
        NewCommand = new RelayCommand(New);
        ViewCommand = new RelayCommand(View, () => Selected != null);
        ImportCommand = new RelayCommand(Import);
        TemplateCommand = new RelayCommand(() => ClientsViewModel.SaveTemplate("employees-template.csv",
            "Name,Contact phone,Contact email,Home address,Position,Hire date,Pay type,Rate\n\"Jane Smith\",\"631-555-0100\",\"jane@example.com\",\"1 Main St\",\"Fabricator\",2026-01-05,Hourly,28\n"));
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Employees.Clear();
        using var db = new AppDbContext();
        foreach (var e in db.Employees.OrderBy(e => e.Name))
            Employees.Add(e);
    }

    private void New()
    {
        var win = new EmployeeEditWindow(new Employee());
        if (win.ShowRecord() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new EmployeeEditWindow(Selected);
        if (win.ShowRecord() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show($"Delete employee \"{Selected.Name}\"? It goes to the trash for 30 days (Settings > Data & backups).",
            "Delete employee", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.Employees.Find(Selected.Id);
        if (entity != null)
        {
            try
            {
                db.Employees.Remove(entity);
                db.SaveChanges();
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateException)
            {
                MessageBox.Show(
                    "This employee has time clock entries or payroll history and can't be deleted. " +
                    "Mark them inactive instead.",
                    "Can't delete", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }
        Reload();
    }

    public void View()
    {
        if (Selected == null) return;
        var win = new EmployeeDetailWindow(Selected.Id) { Owner = Application.Current.MainWindow };
        win.ShowRecord();
        if (win.Changed) Reload();
    }

    private void Import()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "CSV files (*.csv)|*.csv", Title = "Import employees from CSV" };
        if (dlg.ShowDialog() != true) return;
        var fields = new System.Collections.Generic.Dictionary<string, string[]>
        {
            ["name"] = new[] { "Name", "Employee name", "Employee" },
            ["phone"] = new[] { "Contact phone", "Phone" },
            ["email"] = new[] { "Contact email", "Email" },
            ["address"] = new[] { "Home address", "Address" },
            ["position"] = new[] { "Position", "Title", "Job title" },
            ["hired"] = new[] { "Hire date", "Hired" },
            ["type"] = new[] { "Pay type", "Type" },
            ["rate"] = new[] { "Rate", "Pay rate", "Hourly rate", "Salary" },
        };
        System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, string>> recs;
        try { recs = MettleShopManager.Services.CsvService.Records(dlg.FileName, fields); }
        catch (System.Exception ex) { MessageBox.Show($"Could not read that file: {ex.Message}", "Import"); return; }
        using var db = new AppDbContext();
        var seen = db.Employees.Select(e => e.Name.ToLower()).ToList().ToHashSet();
        var add = new System.Collections.Generic.List<Employee>();
        int skip = 0;
        foreach (var r in recs)
        {
            var nm = MettleShopManager.Services.CsvService.Get(r, "name").Trim();
            if (nm == "" || seen.Contains(nm.ToLowerInvariant())) { skip++; continue; }
            seen.Add(nm.ToLowerInvariant());
            var salary = MettleShopManager.Services.CsvService.Get(r, "type").StartsWith("s", System.StringComparison.OrdinalIgnoreCase);
            decimal.TryParse(new string(MettleShopManager.Services.CsvService.Get(r, "rate").Where(ch => char.IsDigit(ch) || ch == '.').ToArray()), out var rate);
            add.Add(new Employee
            {
                Name = nm, Phone = MettleShopManager.Services.CsvService.Get(r, "phone"), Email = MettleShopManager.Services.CsvService.Get(r, "email"),
                Address = MettleShopManager.Services.CsvService.Get(r, "address"), Position = MettleShopManager.Services.CsvService.Get(r, "position"),
                HireDate = MettleShopManager.Services.CsvService.Date(MettleShopManager.Services.CsvService.Get(r, "hired")) ?? System.DateTime.Today,
                PayType = salary ? "Salary" : "Hourly", HourlyRate = salary ? 0 : rate, SalaryPerPeriod = salary ? rate : 0, Active = true,
            });
        }
        if (add.Count == 0) { MessageBox.Show($"Nothing to import. {skip} row(s) had no name or already exist.", "Import"); return; }
        if (MessageBox.Show($"Import {add.Count} new employee(s)?" + (skip > 0 ? $" {skip} row(s) skipped." : ""), "Import employees",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        db.Employees.AddRange(add);
        db.SaveChanges();
        Reload();
    }
}
