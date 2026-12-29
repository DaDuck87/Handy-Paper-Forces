using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.Views;

namespace MettleShopManager.ViewModels;

public record TimeApprovalRow(TimeChange Change, string Warnings);

/// <summary>The financial team's page: changes managers made to recorded time, to approve or reject.</summary>
public class TimeApprovalsViewModel : ViewModelBase
{
    public ObservableCollection<TimeApprovalRow> Waiting { get; } = new();
    public ObservableCollection<TimeChange> Decided { get; } = new();
    /// <summary>The rows picked in the list (Ctrl or Shift picks several).</summary>
    public List<TimeApprovalRow> Picked { get; set; } = new();
    public string WaitingTitle => $"Waiting for approval ({Waiting.Count})";
    public bool NothingWaiting => Waiting.Count == 0;

    public RelayCommand ApproveCommand { get; }
    public RelayCommand RejectCommand { get; }
    public RelayCommand RefreshCommand { get; }

    public TimeApprovalsViewModel()
    {
        ApproveCommand = new RelayCommand(Approve, () => Picked.Count > 0);
        RejectCommand = new RelayCommand(Reject, () => Picked.Count > 0);
        RefreshCommand = new RelayCommand(Reload);
        Reload();
    }

    private void Reload()
    {
        using var db = new AppDbContext();
        Waiting.Clear(); Decided.Clear();
        foreach (var c in TimeChangeService.Waiting(db)) Waiting.Add(new TimeApprovalRow(c, TimeChangeService.Warnings(db, c)));
        foreach (var c in db.TimeChanges.Where(c => c.Status != TimeChange.Pending).OrderByDescending(c => c.DecidedAt).Take(200).ToList()) Decided.Add(c);
        OnPropertyChanged(nameof(WaitingTitle)); OnPropertyChanged(nameof(NothingWaiting));
    }

    private void Approve()
    {
        var rows = Picked.ToList();
        var warnings = rows.Where(r => r.Warnings != "").Select(r => $"- {r.Change.Employee}, {r.Change.WorkDate:d}: {r.Warnings}").ToList();
        if (warnings.Count > 0 && MessageBox.Show("Check this first:\n\n" + string.Join("\n", warnings) + "\n\nApprove anyway?", "Approve time changes",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        Run(rows, r => TimeChangeService.Approve(r.Change.Id), "Approve time changes");
    }

    private void Reject()
    {
        var rows = Picked.ToList();
        if (TextPromptWindow.Ask(null, "Reject time changes", "Why? The manager who made the change sees this. The recorded hours stay as they are.", "Reject", required: true) is not string why) return;
        Run(rows, r => TimeChangeService.Reject(r.Change.Id, why), "Reject time changes");
    }

    private void Run(List<TimeApprovalRow> rows, Func<TimeApprovalRow, string?> act, string title)
    {
        var problems = rows.Select(r => (Row: r, Problem: act(r))).Where(x => x.Problem != null)
            .Select(x => $"- {x.Row.Change.Employee}, {x.Row.Change.WorkDate:d}: {x.Problem}").ToList();
        Reload();
        if (problems.Count > 0) MessageBox.Show("Not done:\n\n" + string.Join("\n", problems), title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
