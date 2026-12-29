using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

/// <summary>One line of the project's Contract &amp; billing tab: a stage (edited there), the rest of the contract, or an approved change order.</summary>
public class BillRowItem : ViewModelBase
{
    private readonly Func<decimal> _contract;
    public BillRowItem(Func<decimal> contract) => _contract = contract;

    public event Action? Changed;
    public bool IsStage { get; init; }
    /// <summary>Stage id; 0 = not saved yet.</summary>
    public int StageId { get; set; }
    private string _otherKey = ProjectBilling.RestKey;
    public string Key { get => IsStage ? ProjectBilling.StageKey(StageId) : _otherKey; set => _otherKey = value; }

    private string _label = "";
    public string Label { get => _label; set => Set(ref _label, value); }

    private decimal _value;
    public decimal Value { get => _value; set { if (Set(ref _value, value)) Refresh(); } }
    /// <summary>As typed: an amount, or a share of the contract ("30%").</summary>
    public string ValueText
    {
        get => Value.ToString("C");
        set => Value = Parse(value, out var pct) is var n && pct ? ProjectBilling.Round(_contract() * n / 100m) : ProjectBilling.Round(n);
    }

    private decimal _billed;
    public decimal Billed { get => _billed; set { if (Set(ref _billed, value)) Refresh(); } }

    private decimal _billNow;
    public decimal BillNow { get => _billNow; set { if (Set(ref _billNow, ProjectBilling.Round(value))) Refresh(); } }
    public string BillNowText { get => BillNow == 0 ? "" : BillNow.ToString("C"); set => BillNow = Parse(value, out var pct) is var n && pct ? Value * n / 100m : n; }

    /// <summary>Percent of this line billed once this bill goes out; typing it fills in the amount.</summary>
    public string UpToText
    {
        get => Value == 0 ? "" : $"{Math.Round((Billed + BillNow) / Value * 100, 2):0.##}%";
        set => BillNow = string.IsNullOrWhiteSpace(value) ? 0 : ProjectBilling.Round(Value * Parse(value, out _) / 100m) - Billed;
    }

    public decimal LeftAfter => Value - Billed - BillNow;
    /// <summary>Billing past what this line is worth.</summary>
    public bool Over => BillNow != 0 && (Value >= 0 ? LeftAfter < -0.005m : LeftAfter > 0.005m);

    private static decimal Parse(string? text, out bool percent)
    {
        var t = (text ?? "").Trim();
        percent = t.EndsWith('%');
        if (percent) t = t[..^1].Trim();
        if (t.Length == 0) return 0;
        if (!decimal.TryParse(t, NumberStyles.Currency, CultureInfo.CurrentCulture, out var n)) throw new FormatException("Enter a number.");
        return n;
    }

    private void Refresh()
    {
        foreach (var n in new[] { nameof(ValueText), nameof(BillNowText), nameof(UpToText), nameof(LeftAfter), nameof(Over) }) OnPropertyChanged(n);
        Changed?.Invoke();
    }
}

/// <summary>The project's contract: original value, stages, change orders, what's billed and what's left (see ProjectBilling).
/// Stages are saved with the project; billed amounts always come from the project's invoices.</summary>
public class ProjectBillingViewModel : ViewModelBase
{
    private readonly Func<decimal> _contract;
    private readonly HashSet<int> _removed = new();
    private int? _projectId;
    private bool _loading;

    public ObservableCollection<BillRowItem> Rows { get; } = new();
    private BillRowItem? _selectedRow;
    public BillRowItem? SelectedRow { get => _selectedRow; set => Set(ref _selectedRow, value); }
    public ObservableCollection<ChangeOrder> ChangeOrders { get; } = new();
    private ChangeOrder? _selectedChange;
    public ChangeOrder? SelectedChange { get => _selectedChange; set => Set(ref _selectedChange, value); }

    private decimal _retainagePct;
    public decimal RetainagePct { get => _retainagePct; set { if (Set(ref _retainagePct, Math.Clamp(value, 0, 100))) Recalc(); } }
    private bool _release;
    /// <summary>Bill the money held back so far with this bill, and hold nothing back from it.</summary>
    public bool Release { get => _release; set { if (Set(ref _release, value)) Recalc(); } }

    public decimal Changes { get; private set; }
    public decimal Pending { get; private set; }
    public decimal Held { get; private set; }
    public decimal Original => _contract();
    public decimal Contract => Original + Changes;
    public decimal Billed { get; private set; }
    public decimal Left => Contract - Billed;
    public bool HasHeld => Held > 0.005m;
    public bool HasChangeOrders => ChangeOrders.Count > 0;
    public string BilledLabel => Contract == 0 ? "Billed so far" : $"Billed so far ({Billed / Contract * 100:0.#}%)";
    public string PendingText => Pending == 0 ? "" : $"{Pending:C} in change orders is waiting for the customer and isn't in the contract yet.";
    public string ReleaseLabel => $"Also bill the retainage held so far ({Held:C})";

    public decimal StagesOver => Math.Max(0, Rows.Where(r => r.IsStage).Sum(r => r.Value) - Original);
    public string Warning => StagesOver > 0.005m ? $"The stages add up to {StagesOver:C} more than the original contract. Lower a stage or raise the contract value." : "";
    public decimal BillWork => Rows.Sum(r => r.BillNow);
    public decimal BillHeld => Release ? 0 : ProjectBilling.Round(BillWork * RetainagePct / 100m);
    public string BillText
    {
        get
        {
            var held = Release ? $" + {Held:C} retainage" : BillHeld != 0 ? $" - {BillHeld:C} held back" : "";
            return $"This bill: {BillWork:C}{held}" + (held == "" ? "" : $" = {BillWork - BillHeld + (Release ? Held : 0):C}") + $" before sales tax. Left to bill afterwards: {Left - BillWork:C}.";
        }
    }

    public ProjectBillingViewModel(int? projectId, Func<decimal> contract)
    {
        _contract = contract;
        Refresh(projectId);
    }

    /// <summary>Reads invoices and change orders again. Stages and amounts being typed stay as they are.</summary>
    public void Refresh(int? projectId)
    {
        var first = _projectId == null;
        _projectId = projectId;
        _loading = true;
        try
        {
            if (projectId is int pid)
            {
                using var db = new AppDbContext();
                var b = ProjectBilling.Build(db, pid);
                var byKey = b.Rows.ToDictionary(r => r.Key);
                if (first)
                {
                    var p = db.Projects.AsNoTracking().Include(x => x.BillingLines).First(x => x.Id == pid);
                    if (!Rows.Any(r => r.IsStage))
                    {
                        _retainagePct = p.RetainagePct;
                        foreach (var l in p.BillingLines.OrderBy(l => l.SortOrder).ThenBy(l => l.Id))
                            Add(new BillRowItem(_contract) { IsStage = true, StageId = l.Id, Label = l.Description, Value = l.Amount });
                    }
                }
                foreach (var r in Rows.Where(r => r.IsStage)) r.Billed = byKey.TryGetValue(r.Key, out var s) ? s.Billed : 0;

                var typed = Rows.Where(r => !r.IsStage).ToDictionary(r => r.Key, r => r.BillNow);
                foreach (var r in Rows.Where(r => !r.IsStage).ToList()) Rows.Remove(r);
                foreach (var r in b.Rows.Where(r => r.Key[0] != 'S'))
                    Add(new BillRowItem(_contract) { Key = r.Key, Label = r.Label, Value = r.Value, Billed = r.Billed, BillNow = typed.GetValueOrDefault(r.Key) });

                Changes = b.Changes; Pending = b.Pending; Held = b.Held; Billed = b.Billed;
                if (!HasHeld) _release = false;
                var sel = SelectedChange?.Id;
                ChangeOrders.Clear();
                foreach (var c in b.ChangeOrders) ChangeOrders.Add(c);
                SelectedChange = ChangeOrders.FirstOrDefault(c => c.Id == sel);
            }
        }
        finally { _loading = false; }
        Recalc();
    }

    private void Add(BillRowItem r, int? at = null)
    {
        r.Changed += Recalc;
        if (at is int i) Rows.Insert(i, r); else Rows.Add(r);
    }

    /// <summary>The rest of the contract follows the stages; it shows when there's something in it.</summary>
    public void Recalc()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            var stages = Rows.Where(r => r.IsStage).ToList();
            var rest = Rows.FirstOrDefault(r => !r.IsStage && r.Key == ProjectBilling.RestKey);
            var value = Original - stages.Sum(s => s.Value);
            if (rest == null && value != 0) Add(rest = new BillRowItem(_contract), stages.Count);
            if (rest != null)
            {
                rest.Label = stages.Count == 0 ? "Contract" : "Rest of the contract";
                rest.Value = value;
                if (value == 0 && rest.Billed == 0) Rows.Remove(rest);
            }
        }
        finally { _loading = false; }
        foreach (var n in new[] { nameof(Original), nameof(Changes), nameof(Pending), nameof(PendingText), nameof(Held), nameof(HasHeld), nameof(Contract), nameof(Billed),
                     nameof(BilledLabel), nameof(Left), nameof(HasChangeOrders), nameof(ReleaseLabel), nameof(Release), nameof(RetainagePct), nameof(Warning), nameof(BillText) })
            OnPropertyChanged(n);
    }

    public void AddStage()
    {
        var r = new BillRowItem(_contract) { IsStage = true, Label = "Stage " + (Rows.Count(x => x.IsStage) + 1) };
        Add(r, Rows.Count(x => x.IsStage));
        SelectedRow = r;
        Recalc();
    }

    /// <summary>Null when removed, or why it can't be.</summary>
    public string? RemoveStage(BillRowItem r)
    {
        if (!r.IsStage) return "Only stages can be removed here. A change order is taken out by undoing its approval.";
        if (r.Billed != 0 || (r.StageId != 0 && Invoiced(r.StageId))) return $"\"{r.Label}\" is already on an invoice, so it can't be removed.";
        if (r.StageId != 0) _removed.Add(r.StageId);
        Rows.Remove(r);
        Recalc();
        return null;
    }

    private static bool Invoiced(int stageId) { using var db = new AppDbContext(); return db.DocItems.Any(i => i.BillingLineId == stageId); }

    public void BillEverything()
    {
        foreach (var r in Rows.ToList())
        {
            var left = r.Value - r.Billed;
            r.BillNow = Math.Sign(left) == Math.Sign(r.Value) ? left : 0;
        }
        if (HasHeld) Release = true;
    }

    public void ClearBill()
    {
        foreach (var r in Rows.ToList()) r.BillNow = 0;
        Release = false;
    }

    /// <summary>What to bill, by line. Read after the project is saved, when new stages have their ids.</summary>
    public Dictionary<string, decimal> Amounts() => Rows.Where(r => r.BillNow != 0).ToDictionary(r => r.Key, r => r.BillNow);

    // ---- Saved with the project ----
    /// <summary>Puts the stages on the project (loaded with its BillingLines); call the result once it's saved.</summary>
    public Action SaveTo(Project p)
    {
        p.RetainagePct = RetainagePct;
        p.BillingLines.RemoveAll(l => _removed.Contains(l.Id));
        var made = new List<(BillRowItem Item, ProjectBillingLine Line)>();
        int order = 0;
        foreach (var r in Rows.Where(r => r.IsStage))
        {
            var line = r.StageId != 0 ? p.BillingLines.FirstOrDefault(l => l.Id == r.StageId) : null;
            if (line == null) p.BillingLines.Add(line = new ProjectBillingLine());
            line.SortOrder = order++;
            line.Description = r.Label.Trim();
            line.Amount = r.Value;
            made.Add((r, line));
        }
        return () => { foreach (var (item, line) in made) item.StageId = line.Id; _removed.Clear(); };
    }
}
