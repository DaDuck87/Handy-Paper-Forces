using System;
using System.Collections.ObjectModel;
using System.Linq;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Views;
using Microsoft.EntityFrameworkCore;

namespace HandyPaperForces.ViewModels;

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

        using var db = new AppDbContext();
        var today = DateTime.Today;

        var openInvoices = db.Documents
            .Include(d => d.Items)
            .Include(d => d.Payments)
            .Where(d => d.Type == DocType.Invoice)
            .AsEnumerable()
            .Where(d => d.Balance > 0)
            .OrderBy(d => d.EffectiveDue)
            .ToList();

        foreach (var d in openInvoices)
        {
            int daysOverdue = (int)(today - d.EffectiveDue).TotalDays; // no due date = 30 days after the invoice date
            string bucket = daysOverdue <= 0 ? "Current" :
                             daysOverdue <= 30 ? "1-30 days" :
                             daysOverdue <= 60 ? "31-60 days" :
                             daysOverdue <= 90 ? "61-90 days" : "90+ days";

            Invoices.Add(new AROverdueRow
            {
                DocumentId = d.Id,
                Number = d.Number,
                CustomerName = d.CustomerName,
                CustomerEmail = d.CustomerEmail,
                Due = d.EffectiveDue,
                Balance = d.Balance,
                DaysOverdue = daysOverdue,
                Bucket = bucket
            });
        }

        foreach (var label in new[] { "Current", "1-30 days", "31-60 days", "61-90 days", "90+ days" })
        {
            var rows = Invoices.Where(i => i.Bucket == label).ToList();
            Buckets.Add(new ARAgingBucket { Label = label, Count = rows.Count, Total = rows.Sum(r => r.Balance) });
        }

        OnPropertyChanged(nameof(GrandTotal));
    }

    private void DraftReminder()
    {
        if (Selected == null) return;
        var win = new ReminderEmailWindow(Selected);
        win.ShowDialog();
    }
}
