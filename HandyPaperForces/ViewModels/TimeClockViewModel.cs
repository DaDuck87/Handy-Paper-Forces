using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

public class TimeClockViewModel : ViewModelBase
{
    public ObservableCollection<Employee> Employees { get; } = new();

    private Employee? _selectedEmployee;
    public Employee? SelectedEmployee
    {
        get => _selectedEmployee;
        set { Set(ref _selectedEmployee, value); OnPropertyChanged(nameof(SelectedEmployeeStatus)); }
    }

    public string SelectedEmployeeStatus
    {
        get
        {
            if (SelectedEmployee == null) return "";
            using var db = new AppDbContext();
            var open = db.TimeClockEntries.Any(t => t.EmployeeId == SelectedEmployee.Id && t.ClockOut == null);
            return open ? "Currently clocked in" : "Currently clocked out";
        }
    }

    public ObservableCollection<TimeClockEntry> Entries { get; } = new();

    private TimeClockEntry? _selected;
    public TimeClockEntry? Selected { get => _selected; set => Set(ref _selected, value); }

    public RelayCommand ClockInCommand { get; }
    public RelayCommand ClockOutCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    public TimeClockViewModel()
    {
        ClockInCommand = new RelayCommand(ClockIn, () => SelectedEmployee != null && SelectedEmployeeStatus != "Currently clocked in");
        ClockOutCommand = new RelayCommand(ClockOut, () => SelectedEmployee != null && SelectedEmployeeStatus == "Currently clocked in");
        EditCommand = new RelayCommand(Edit, () => Selected != null);
        DeleteCommand = new RelayCommand(Delete, () => Selected != null);
        Reload();
    }

    public void Reload()
    {
        Employees.Clear();
        Entries.Clear();

        using var db = new AppDbContext();
        foreach (var e in db.Employees.Where(e => e.Active).OrderBy(e => e.Name))
            Employees.Add(e);

        foreach (var t in db.TimeClockEntries.Include(t => t.Employee).OrderByDescending(t => t.ClockIn).Take(300))
            Entries.Add(t);

        OnPropertyChanged(nameof(SelectedEmployeeStatus));
    }

    private void ClockIn()
    {
        if (SelectedEmployee == null) return;
        using var db = new AppDbContext();
        db.TimeClockEntries.Add(new TimeClockEntry { EmployeeId = SelectedEmployee.Id, ClockIn = DateTime.Now });
        db.SaveChanges();
        Reload();
    }

    private void ClockOut()
    {
        if (SelectedEmployee == null) return;
        using var db = new AppDbContext();
        var open = db.TimeClockEntries
            .Where(t => t.EmployeeId == SelectedEmployee.Id && t.ClockOut == null)
            .OrderByDescending(t => t.ClockIn)
            .FirstOrDefault();
        if (open == null) return;
        open.ClockOut = DateTime.Now;
        db.SaveChanges();
        Reload();
    }

    private void Edit()
    {
        if (Selected == null) return;
        var win = new TimeClockEntryEditWindow(Selected.Id);
        if (win.ShowDialog() == true) Reload();
    }

    private void Delete()
    {
        if (Selected == null) return;
        var r = MessageBox.Show("Delete this time clock entry? This cannot be undone.",
            "Delete entry", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (r != MessageBoxResult.Yes) return;

        using var db = new AppDbContext();
        var entity = db.TimeClockEntries.Find(Selected.Id);
        if (entity != null)
        {
            db.TimeClockEntries.Remove(entity);
            db.SaveChanges();
        }
        Reload();
    }
}
