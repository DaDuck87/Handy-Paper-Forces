using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;

namespace HandyPaperForces.ViewModels;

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
    public RelayCommand NewCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public EmployeesViewModel()
    {
        NewCommand = new RelayCommand(New);
        ViewCommand = new RelayCommand(View, () => Selected != null);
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
        if (win.ShowDialog() == true) Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new EmployeeEditWindow(Selected);
        if (win.ShowDialog() == true) Reload();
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
        win.ShowDialog();
        if (win.Changed) Reload();
    }
}
