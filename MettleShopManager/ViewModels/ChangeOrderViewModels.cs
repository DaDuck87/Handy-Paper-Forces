using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.ViewModels;

public class ChangeOrderLineItem : ViewModelBase
{
    /// <summary>Markup in percent, from the change order.</summary>
    public Func<decimal> Markup { get; set; } = () => 0;
    public event Action? Changed;

    private string _category = "Materials";
    public string Category { get => _category; set => Set(ref _category, value); }
    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }
    private decimal _qty = 1;
    public decimal Qty { get => _qty; set { if (Set(ref _qty, value)) Raise(); } }
    private string _unit = "ea";
    public string Unit { get => _unit; set => Set(ref _unit, value); }
    private decimal _unitCost;
    /// <summary>Typing a cost fills in the price with the markup; the price can still be typed over.</summary>
    public decimal UnitCost { get => _unitCost; set { if (Set(ref _unitCost, value)) Reprice(); } }
    private decimal _unitPrice;
    public decimal UnitPrice { get => _unitPrice; set { if (Set(ref _unitPrice, value)) Raise(); } }
    public decimal Amount => Qty * UnitPrice;

    public void Reprice()
    {
        if (UnitCost != 0) UnitPrice = ProjectBilling.Round(UnitCost * (1 + Markup() / 100m));
        Raise();
    }

    /// <summary>Fills the line from a saved one without working the price out again.</summary>
    public ChangeOrderLineItem Load(ChangeOrderItem i)
    {
        _category = i.Category; _description = i.Description; _qty = i.Qty; _unit = i.Unit; _unitCost = i.UnitCost; _unitPrice = i.UnitPrice;
        return this;
    }

    private void Raise() { OnPropertyChanged(nameof(Amount)); Changed?.Invoke(); }
}

public class ChangeOrderEditViewModel : ViewModelBase
{
    private int _id;
    public int Id => _id;
    public bool IsSaved => _id != 0;
    public bool IsNew => _id == 0;

    public List<Project> Projects { get; }
    private Project? _project;
    public Project? SelectedProject
    {
        get => _project;
        set
        {
            if (!Set(ref _project, value)) return;
            if (IsNew) StartFor(value);
            Recalc();
        }
    }

    private int _number;
    public int Number { get => _number; private set { Set(ref _number, value); OnPropertyChanged(nameof(Heading)); } }
    public string Heading => $"Change order {DocNumbers.Label("CO", Number)}";
    private string _title = "";
    public string Title { get => _title; set => Set(ref _title, value); }
    private string _description = "";
    public string Description { get => _description; set => Set(ref _description, value); }
    private DateTime _date = DateTime.Today;
    public DateTime Date { get => _date; set => Set(ref _date, value); }
    private int _extraDays;
    public int ExtraDays { get => _extraDays; set => Set(ref _extraDays, value); }
    private decimal _markup;
    public decimal MarkupPct { get => _markup; set { if (Set(ref _markup, value)) foreach (var l in Lines) l.Reprice(); } }

    private string _status = ChangeOrder.Draft;
    public string Status { get => _status; private set { Set(ref _status, value); RaiseStatus(); } }
    public bool IsApproved => Status == ChangeOrder.Approved;
    public bool IsEditable => !IsApproved;
    public bool CanPickProject => IsNew;
    public bool IsSent { get => Status == ChangeOrder.Sent; set => Status = value ? ChangeOrder.Sent : ChangeOrder.Draft; }
    public bool CanMarkSent => Status is ChangeOrder.Draft or ChangeOrder.Sent;
    public bool CanReopen => Status is ChangeOrder.Approved or ChangeOrder.Declined;
    public string ReopenLabel => IsApproved ? "Undo approval" : "Open it again";

    public string[] Categories { get; } = ProjectSheetLine.Categories;
    public ObservableCollection<ChangeOrderLineItem> Lines { get; } = new();
    public decimal Price => ProjectBilling.Round(Lines.Sum(l => l.Amount));
    public decimal Cost => Lines.Sum(l => l.Qty * l.UnitCost);
    public string PriceText => $"Price {Price:C}" + (Cost != 0 ? $"  (your cost {Cost:C})" : "");
    private decimal _contractWithout;
    public string ContractText => SelectedProject == null ? "" : IsApproved
        ? $"In the contract: {_contractWithout:C} + {Price:C} = {_contractWithout + Price:C} before sales tax."
        : $"Contract now: {_contractWithout:C}. With this change: {_contractWithout + Price:C} before sales tax.";

    // The customer's answer
    public string[] ApprovalMethods { get; } = ChangeOrder.ApprovalMethods;
    private string _approvedBy = "";
    public string ApprovedBy { get => _approvedBy; set => Set(ref _approvedBy, value); }
    private DateTime? _approvedAt = DateTime.Today;
    public DateTime? ApprovedAt { get => _approvedAt; set => Set(ref _approvedAt, value); }
    private string _method = ChangeOrder.ApprovalMethods[0];
    public string ApprovalMethod { get => _method; set => Set(ref _method, value); }
    private string _reference = "";
    public string ApprovalReference { get => _reference; set => Set(ref _reference, value); }
    private string _recordedBy = "";
    public string StatusText => Status switch
    {
        ChangeOrder.Approved => "Approved" + (_recordedBy == "" ? "" : $", recorded by {_recordedBy}"),
        ChangeOrder.Declined => "Declined by the customer" + (_recordedBy == "" ? "" : $", recorded by {_recordedBy}"),
        ChangeOrder.Sent => "Sent, waiting for the customer",
        _ => "Draft",
    };

    public ChangeOrderEditViewModel(int? id, int? projectId = null)
    {
        using var db = new AppDbContext();
        Projects = db.Projects.AsNoTracking().OrderBy(p => p.Name).ToList();
        if (id is int cid)
        {
            _id = cid;
            Load(db);
        }
        else SelectedProject = Projects.FirstOrDefault(p => p.Id == projectId);
        Lines.CollectionChanged += (_, _) => Recalc();
    }

    private void Load(AppDbContext db)
    {
        var c = db.ChangeOrders.AsNoTracking().Include(x => x.Items).First(x => x.Id == _id);
        LoadedVersion = c.Version;
        _number = c.Number; _title = c.Title; _description = c.Description; _date = c.Date; _extraDays = c.ExtraDays; _markup = c.MarkupPct;
        _project = Projects.FirstOrDefault(p => p.Id == c.ProjectId);
        Lines.Clear();
        foreach (var i in c.Items.OrderBy(i => i.SortOrder)) Hook(new ChangeOrderLineItem().Load(i));
        LoadAnswer(c);
        Recalc();
    }

    private void LoadAnswer(ChangeOrder c)
    {
        ApprovedBy = c.ApprovedBy;
        ApprovedAt = c.ApprovedAt ?? DateTime.Today;
        ApprovalMethod = c.ApprovalMethod == "" ? ChangeOrder.ApprovalMethods[0] : c.ApprovalMethod;
        ApprovalReference = c.ApprovalReference;
        _recordedBy = c.RecordedBy;
        Status = c.Status;
        RaiseStatus();
    }

    /// <summary>A new change order takes the project's next number, and its contingency and markup.</summary>
    private void StartFor(Project? p)
    {
        if (p == null) { Number = 0; return; }
        using var db = new AppDbContext();
        Number = db.UsedChangeOrderNumbers(p.Id).DefaultIfEmpty(0).Max() + 1;
        MarkupPct = ProjectBilling.Round(((1 + p.SheetContingency / 100m) * (1 + p.SheetMarkup / 100m) - 1) * 100m);
    }

    private void Hook(ChangeOrderLineItem l) { l.Markup = () => MarkupPct; l.Changed += Recalc; Lines.Add(l); }
    public void AddLine() => Hook(new ChangeOrderLineItem());
    public void RemoveLine(ChangeOrderLineItem l) => Lines.Remove(l);

    private void Recalc()
    {
        _contractWithout = 0;
        if (SelectedProject is Project p)
            try
            {
                using var db = new AppDbContext();
                var b = ProjectBilling.Build(db, p.Id);
                _contractWithout = b.Original + b.ChangeOrders.Where(c => c.IsApproved && c.Id != _id).Sum(c => c.Price);
            }
            catch (InvalidOperationException) { }   // the project was deleted meanwhile
        RaiseMoney();
    }

    private void RaiseMoney() { foreach (var n in new[] { nameof(Price), nameof(PriceText), nameof(ContractText) }) OnPropertyChanged(n); }
    private void RaiseStatus()
    {
        foreach (var n in new[] { nameof(IsApproved), nameof(IsEditable), nameof(IsSent), nameof(CanMarkSent), nameof(CanReopen), nameof(ReopenLabel), nameof(StatusText), nameof(ContractText), nameof(CanPickProject), nameof(IsSaved) })
            OnPropertyChanged(n);
    }

    /// <summary>What still has to be filled in, or null.</summary>
    public string? Missing() =>
        SelectedProject == null ? "Pick the project this change belongs to." : string.IsNullOrWhiteSpace(Title) ? "Give the change a short title." : null;

    /// <summary>False when it wasn't saved; <paramref name="problem"/> says why, unless the user was already asked.</summary>
    public bool Save(out string? problem)
    {
        problem = Missing();
        if (problem != null) return false;
        using var db = new AppDbContext();
        var c = IsSaved ? db.ChangeOrders.Include(x => x.Items).FirstOrDefault(x => x.Id == _id) : new ChangeOrder { ProjectId = SelectedProject!.Id };
        if (c == null) { problem = "This change order has been deleted."; return false; }
        if (IsApproved && c.IsApproved) return true;   // nothing on it can change
        if (c.IsApproved) { problem = "Someone has approved this change order since you opened it. Close it and open it again."; return false; }
        if (!VersionOk(db, c, "change order")) return false;
        if (IsNew)
        {
            var used = db.UsedChangeOrderNumbers(c.ProjectId);
            if (used.Contains(Number) || Number < 1) Number = used.DefaultIfEmpty(0).Max() + 1;
            db.ChangeOrders.Add(c);
        }
        c.Number = Number;
        c.Title = Title.Trim(); c.Description = Description.Trim(); c.Date = Date; c.ExtraDays = ExtraDays; c.MarkupPct = MarkupPct; c.Status = Status;
        c.Items.Clear();
        int order = 0;
        foreach (var l in Lines.Where(l => !string.IsNullOrWhiteSpace(l.Description) || l.Amount != 0 || l.UnitCost != 0))
            c.Items.Add(new ChangeOrderItem
            {
                SortOrder = order++, Category = l.Category, Description = l.Description.Trim(), Qty = l.Qty, Unit = l.Unit.Trim(), UnitCost = l.UnitCost, UnitPrice = l.UnitPrice,
            });
        db.SaveChanges();
        _id = c.Id;
        VersionSaved(c);
        RaiseStatus();
        return true;
    }

    public string? Approve(byte[]? signature = null)
    {
        if (string.IsNullOrWhiteSpace(ApprovedBy)) return "Enter who approved it for the customer.";
        if (!Save(out var problem)) return problem ?? "";
        return After(ChangeOrderRules.Approve(_id, ApprovedBy, ApprovedAt ?? DateTime.Today, ApprovalMethod, ApprovalReference, AppDbContext.CurrentUserName, signature));
    }

    public string? Decline()
    {
        if (!Save(out var problem)) return problem ?? "";
        return After(ChangeOrderRules.Decline(_id, AppDbContext.CurrentUserName));
    }

    public string? Reopen() => After(ChangeOrderRules.Reopen(_id));

    private string? After(string? problem)
    {
        if (problem != null) return problem;
        using var db = new AppDbContext();
        var c = db.ChangeOrders.AsNoTracking().First(x => x.Id == _id);
        LoadedVersion = c.Version;
        LoadAnswer(c);
        Recalc();
        return null;
    }
}
