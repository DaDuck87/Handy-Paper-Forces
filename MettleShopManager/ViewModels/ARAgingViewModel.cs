using System;
using System.Collections.ObjectModel;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Views;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class ARAgingViewModel : ViewModelBase
{
    public ObservableCollection<ARAgingBucket> Buckets { get; } = new();
    public ObservableCollection<AROverdueRow> Invoices { get; } = new();

    public decimal GrandTotal => Invoices.Sum(i => i.Balance);

    private AROverdueRow? _selected;
    public AROverdueRow? Selected { get => _selected; set => Set(ref _selected, value); }

    public RelayCommand DraftReminderCommand { get; }
    public RelayCommand RefreshCommand { get; }

    public ARAgingViewModel()
    {
        DraftReminderCommand = new RelayCommand(DraftReminder, () => Selected != null);
        RefreshCommand = new RelayCommand(Reload);
        Reload();
    }

    public void Reload()
    {
        Invoices.Clear();
        Buckets.Clear();

        var (rows, buckets) = Services.ARAgingService.Build(DateTime.Today);
        foreach (var r in rows) Invoices.Add(r);
        foreach (var b in buckets) Buckets.Add(b);

        OnPropertyChanged(nameof(GrandTotal));
    }

    private void DraftReminder()
    {
        if (Selected == null) return;
        var win = new ReminderEmailWindow(Selected);
        win.ShowDialog();
    }
}
