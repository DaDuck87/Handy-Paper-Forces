using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Views;

/// <summary>
/// The old program's Documents page: folders of invoices and estimates by client, every form tied to
/// each project (invoices, estimates, work orders, POs, RFQs, RFIs and files), and work orders by client.
/// </summary>
public partial class DocumentsFolderView : UserControl
{
    private record Leaf(string Text, string Search, Action Open);

    private readonly bool _showInvoices = PageAccess.CanOpenRecord("Invoice");
    private List<Document> _docs = new();
    private List<WorkOrder> _wos = new();
    private List<Project> _projects = new();
    private List<PurchaseOrder> _pos = new();
    private List<Rfq> _rfqs = new();
    private List<Rfi> _rfis = new();
    private List<ChangeOrder> _changes = new();

    public DocumentsFolderView()
    {
        InitializeComponent();
        if (!_showInvoices) IntroText.Text = IntroText.Text.Replace("Every invoice, estimate", "Every estimate");
        Loaded += (_, _) => { LoadData(); Build(); };
    }

    private void LoadData()
    {
        using var db = new AppDbContext();
        _docs = db.Documents.Include(d => d.Items).Include(d => d.Payments).Include(d => d.Client).AsNoTracking().ToList()
            .Where(d => d.Type != DocType.Invoice || _showInvoices).ToList();
        _wos = db.WorkOrders.Include(w => w.Client).AsNoTracking().ToList();
        _projects = db.Projects.Include(p => p.Client).Include(p => p.Attachments).AsNoTracking().ToList();
        _pos = db.PurchaseOrders.Include(p => p.Items).Include(p => p.Vendor).AsNoTracking().ToList();
        _rfqs = db.Rfqs.AsNoTracking().ToList();
        _rfis = db.Rfis.AsNoTracking().ToList();
        if (PageAccess.CanOpenRecord("Change Order")) _changes = db.ChangeOrders.Include(c => c.Items).AsNoTracking().ToList();
    }

    private static string Cust(Document d) => d.Client?.Name is { Length: > 0 } n ? n : string.IsNullOrWhiteSpace(d.CustomerName) ? "(No client)" : d.CustomerName.Trim();
    private static string Cust(WorkOrder w) => w.Client?.Name is { Length: > 0 } n ? n : "(No client)";
    private Window? Owner => Window.GetWindow(this);

    private void Reload() { LoadData(); Build(); }

    private void Build()
    {
        var q = (SearchBox.Text ?? "").Trim().ToLowerInvariant();
        bool force = q.Length > 0;
        Tree.Items.Clear();

        foreach (var (type, label) in new[] { (DocType.Invoice, "Invoices"), (DocType.Estimate, "Estimates") })
        {
            if (type == DocType.Invoice && !_showInvoices) continue;
            var items = _docs.Where(d => d.Type == type).Select(d => (d, leaf: DocLeaf(d))).Where(x => !force || x.leaf.Search.Contains(q)).ToList();
            var groups = items.GroupBy(x => Cust(x.d), StringComparer.OrdinalIgnoreCase).OrderBy(g => g.Key).ToList();
            var owed = type == DocType.Invoice ? items.Sum(x => x.d.Balance) : 0;
            var top = Folder($"{label}  ·  {groups.Count} client{(groups.Count == 1 ? "" : "s")} · {items.Count} document{(items.Count == 1 ? "" : "s")}" +
                             (type == DocType.Invoice ? $" · {owed:C} due" : ""), force);
            foreach (var g in groups)
            {
                var bal = g.Sum(x => x.d.Balance);
                var sub = Folder($"{g.Key}  ·  {g.Count()} · " + (type == DocType.Invoice ? (bal > 0 ? $"{bal:C} due" : "paid up") : g.Sum(x => x.d.Total).ToString("C")), force);
                foreach (var x in g.OrderByDescending(x => x.d.Date)) sub.Items.Add(LeafItem(x.leaf));
                top.Items.Add(sub);
            }
            if (groups.Count == 0) top.Items.Add(Empty(force ? "No matches." : $"No {label.ToLower()} yet."));
            Tree.Items.Add(top);
        }

        // Projects: client folder → project folder → every linked form.
        var projItems = new List<(Project p, List<Leaf> forms)>();
        foreach (var p in _projects)
        {
            var forms = FormsOf(p);
            var projText = $"{p.Name} {p.Number} {p.Status} {p.Client?.Name}".ToLowerInvariant();
            if (force && !projText.Contains(q) && !forms.Any(f => f.Search.Contains(q))) continue;
            projItems.Add((p, forms));
        }
        var pGroups = projItems.GroupBy(x => x.p.Client?.Name is { Length: > 0 } n ? n : "(No client)").OrderBy(g => g.Key).ToList();
        var ptop = Folder($"Projects  ·  {pGroups.Count} client{(pGroups.Count == 1 ? "" : "s")} · {projItems.Count} project{(projItems.Count == 1 ? "" : "s")} · {projItems.Sum(x => x.forms.Count)} forms", force);
        foreach (var g in pGroups)
        {
            var cf = Folder($"{g.Key}  ·  {g.Count()}", force);
            foreach (var (p, forms) in g.OrderBy(x => x.p.Name))
            {
                var pf = Folder($"{p.Name}  ·  PRJ:{p.Number} · {p.Status} · {forms.Count} form{(forms.Count == 1 ? "" : "s")}", force);
                pf.Items.Add(LeafItem(new Leaf($"Project  ·  {p.Name}  ·  start {p.StartDate:MM/dd/yyyy}", "", () => { new ProjectEditWindow(p.Id) { Owner = Owner }.ShowRecord(); Reload(); })));
                foreach (var f in forms) pf.Items.Add(LeafItem(f));
                if (forms.Count == 0) pf.Items.Add(Empty("No forms are linked to this project yet. Pick this project on an invoice, estimate, work order, PO, RFQ or RFI."));
                cf.Items.Add(pf);
            }
            ptop.Items.Add(cf);
        }
        if (pGroups.Count == 0) ptop.Items.Add(Empty(force ? "No matches." : "No projects yet."));
        Tree.Items.Add(ptop);

        // Work orders by client.
        var wl = _wos.Select(w => (w, leaf: WoLeaf(w))).Where(x => !force || x.leaf.Search.Contains(q)).ToList();
        var wGroups = wl.GroupBy(x => Cust(x.w)).OrderBy(g => g.Key).ToList();
        var wtop = Folder($"Work Orders  ·  {wGroups.Count} folder{(wGroups.Count == 1 ? "" : "s")} · {wl.Count} item{(wl.Count == 1 ? "" : "s")}", force);
        foreach (var g in wGroups)
        {
            var f = Folder($"{g.Key}  ·  {g.Count()}", force);
            foreach (var x in g.OrderByDescending(x => x.w.Number)) f.Items.Add(LeafItem(x.leaf));
            wtop.Items.Add(f);
        }
        if (wGroups.Count == 0) wtop.Items.Add(Empty(force ? "No matches." : "No work orders yet."));
        Tree.Items.Add(wtop);

        Hint.Text = force ? $"{_docs.Count(d => DocLeaf(d).Search.Contains(q)) + wl.Count} matching item(s)" : "";
    }

    private Leaf DocLeaf(Document d)
    {
        var text = $"{MettleShopManager.Data.DocNumbers.Title(d.Type, d.Number)}  ·  {d.Date:MM/dd/yyyy}  ·  {d.Status}{(d.IsOverdue ? $" · {(DateTime.Today - d.EffectiveDue).Days}d OVERDUE" : "")}  ·  {d.Total:C}" +
                   (d.Type == DocType.Invoice && d.Balance > 0 ? $"  ·  balance {d.Balance:C}" : "");
        return new Leaf(text, $"{d.Number} {Cust(d)} {d.Type} {d.Status} {d.Job}".ToLowerInvariant(),
            () => { new DocumentEditWindow(d.Type, d.Id) { Owner = Owner }.ShowRecord(); Reload(); });
    }

    private Leaf WoLeaf(WorkOrder w) => new(
        $"Work Order WO:{w.Number}  ·  {(w.ScheduledDate is DateTime s ? s.ToString("MM/dd/yyyy") : "not scheduled")}  ·  {w.Status}  ·  {(string.IsNullOrWhiteSpace(w.AssignedTo) ? "unassigned" : w.AssignedTo)}" +
        (string.IsNullOrWhiteSpace(w.Job) ? "" : $"  ·  {w.Job}"),
        $"{w.Number} {Cust(w)} {w.Status} {w.Job}".ToLowerInvariant(),
        () => { new WorkOrderEditWindow(w.Id, null) { Owner = Owner }.ShowRecord(); Reload(); });

    private List<Leaf> FormsOf(Project p)
    {
        var list = new List<(DateTime date, Leaf leaf)>();
        foreach (var d in _docs.Where(d => d.ProjectId == p.Id)) list.Add((d.Date, DocLeaf(d)));
        foreach (var w in _wos.Where(w => w.ProjectId == p.Id)) list.Add((w.ScheduledDate ?? w.Date, WoLeaf(w)));
        foreach (var o in _pos.Where(o => o.ProjectId == p.Id))
            list.Add((o.Date, new Leaf($"Purchase Order PO:{o.Number}  ·  {o.Date:MM/dd/yyyy}  ·  {o.Status}  ·  {o.Vendor?.Name}  ·  {o.Total:C}",
                $"{o.Number} purchase order {o.Vendor?.Name}".ToLowerInvariant(),
                () => { new PurchaseOrderEditWindow(o.Id) { Owner = Owner }.ShowRecord(); Reload(); })));
        foreach (var r in _rfqs.Where(r => r.ProjectId == p.Id))
            list.Add((r.Date, new Leaf($"RFQ:{r.Number}  ·  {r.Date:MM/dd/yyyy}  ·  {r.Status}  ·  {r.Subject}", $"{r.Number} rfq {r.Subject}".ToLowerInvariant(),
                () => { new RfqEditWindow(r.Id) { Owner = Owner }.ShowRecord(); Reload(); })));
        foreach (var r in _rfis.Where(r => r.ProjectId == p.Id))
            list.Add((r.Date, new Leaf($"RFI:{r.Number}  ·  {r.Date:MM/dd/yyyy}  ·  {r.Status}  ·  {r.Subject}" + (r.CostImpact != 0 ? $"  ·  {r.CostImpact:C}" : ""),
                $"{r.Number} rfi {r.Subject}".ToLowerInvariant(),
                () =>
                {
                    using var db = new AppDbContext();
                    var fresh = db.Rfis.Include(x => x.Project).FirstOrDefault(x => x.Id == r.Id);
                    if (fresh != null) new RfiEditWindow(fresh) { Owner = Owner }.ShowRecord();
                    Reload();
                })));
        foreach (var c in _changes.Where(c => c.ProjectId == p.Id))
            list.Add((c.Date, new Leaf($"Change Order {c.NumberLabel}  ·  {c.Date:MM/dd/yyyy}  ·  {c.Status}  ·  {c.Title}  ·  {c.Price:C}", $"{c.NumberLabel} change order {c.Title}".ToLowerInvariant(),
                () => { new ChangeOrderEditWindow(c.Id) { Owner = Owner }.ShowRecord(); Reload(); })));
        foreach (var a in p.Attachments)
            list.Add((a.AddedAt, new Leaf($"{Path.GetExtension(a.FileName).TrimStart('.').ToUpperInvariant()} file  ·  {a.FileName}  ·  added {a.AddedAt:MM/dd/yyyy}",
                $"{a.FileName} file".ToLowerInvariant(), () => OpenFile(a.RelativePath))));
        return list.OrderByDescending(x => x.date).Select(x => x.leaf).ToList();
    }

    private static void OpenFile(string rel)
    {
        var full = AttachmentFileService.FullPath(rel);
        if (!File.Exists(full)) { MessageBox.Show("That file is no longer in the data folder.", "Open file"); return; }
        try { MettleShopManager.Services.SafeOpen.Open(full); }
        catch (Exception ex) { MessageBox.Show("Could not open the file: " + ex.Message, "Open file"); }
    }

    private static TreeViewItem Folder(string text, bool open) => new()
    {
        Header = new TextBlock { Text = "📁 " + text, FontWeight = FontWeights.SemiBold },
        IsExpanded = open,
    };

    private static TreeViewItem LeafItem(Leaf l) => new() { Header = new TextBlock { Text = l.Text }, Tag = l };
    private static TreeViewItem Empty(string text) => new() { Header = new TextBlock { Text = text, FontStyle = FontStyles.Italic, Opacity = 0.7 } };

    private void OpenSelected()
    {
        if (Tree.SelectedItem is TreeViewItem { Tag: Leaf l }) l.Open();
    }

    private void Tree_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Tree.SelectedItem is TreeViewItem { Tag: Leaf }) { e.Handled = true; OpenSelected(); }
    }

    private void Tree_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; OpenSelected(); }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) { if (IsLoaded) Build(); }
    private void Refresh_Click(object sender, RoutedEventArgs e) => Reload();
    private void Expand_Click(object sender, RoutedEventArgs e) => SetAll(Tree.Items, true);
    private void Collapse_Click(object sender, RoutedEventArgs e) => SetAll(Tree.Items, false);

    private static void SetAll(ItemCollection items, bool open)
    {
        foreach (var o in items)
            if (o is TreeViewItem t && t.Items.Count > 0) { t.IsExpanded = open; SetAll(t.Items, open); }
    }
}
