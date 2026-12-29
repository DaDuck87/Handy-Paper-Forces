using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Data;
using MettleShopManager.Models;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Services;

/// <summary>
/// Old BOMs tab extras: release a new revision (the current lines go into the revision history),
/// compare the current BOM with an older revision, copy a BOM to another part, and import BOM lines from CSV.
/// </summary>
public static class BomTools
{
    public record Line(int? PartId, int? HousePartId, decimal Qty, decimal ScrapPct, string Reference, string Note);
    public record DiffRow(string Change, string Component, string Qty, string Scrap);

    /// <summary>Old nextRev: 3 → 4, B → C, anything else gets a "1" added (A → A1 when it isn't a single letter).</summary>
    public static string NextRev(string? r)
    {
        r = (r ?? "").Trim();
        if (r.Length > 0 && r.All(char.IsDigit)) return (long.Parse(r) + 1).ToString();
        if (r.Length == 1 && char.IsLetter(r[0]) && char.ToUpperInvariant(r[0]) < 'Z') return ((char)(char.ToUpperInvariant(r[0]) + 1)).ToString();
        return (r.Length == 0 ? "A" : r) + "1";
    }

    private static List<Line> CurrentLines(AppDbContext db, int hpId) =>
        db.BomItems.Where(b => b.HousePartId == hpId).ToList()
            .Select(b => new Line(b.ComponentPartId, b.ComponentHousePartId, b.Quantity, b.ScrapPct, b.Reference, b.Note)).ToList();

    /// <summary>Saves the current BOM as revision history and moves the part to the next revision. Returns the new revision.</summary>
    public static string Release(int hpId)
    {
        using var db = new AppDbContext();
        var hp = db.HouseParts.First(h => h.Id == hpId);
        db.BomRevisions.Add(new BomRevision { HousePartId = hpId, Rev = hp.Revision, Date = DateTime.Today, LinesJson = JsonSerializer.Serialize(CurrentLines(db, hpId)) });
        hp.Revision = NextRev(hp.Revision);
        db.SaveChanges();
        return hp.Revision;
    }

    public static List<BomRevision> Revisions(int hpId)
    {
        using var db = new AppDbContext();
        return db.BomRevisions.Where(r => r.HousePartId == hpId).ToList().OrderByDescending(r => r.Date).ThenByDescending(r => r.Id).ToList();
    }

    public static List<DiffRow> Compare(int hpId, BomRevision old)
    {
        using var db = new AppDbContext();
        var parts = db.Parts.ToDictionary(p => p.Id, p => $"{p.PartNumber} — {p.Name}");
        var houses = db.HouseParts.ToDictionary(p => p.Id, p => $"{p.PartNumber} — {p.Name}");
        string Key(Line l) => l.PartId is int p ? "P" + p : "H" + l.HousePartId;
        string Name(Line l) => l.PartId is int p ? (parts.TryGetValue(p, out var n) ? n : "(deleted part)") : l.HousePartId is int h && houses.TryGetValue(h, out var hn) ? hn : "(deleted part)";
        var before = (JsonSerializer.Deserialize<List<Line>>(old.LinesJson) ?? new()).GroupBy(Key).ToDictionary(g => g.Key, g => g.First());
        var now = CurrentLines(db, hpId).GroupBy(Key).ToDictionary(g => g.Key, g => g.First());
        var rows = new List<DiffRow>();
        foreach (var (k, l) in now) if (!before.ContainsKey(k)) rows.Add(new("Added", Name(l), $"{l.Qty:0.###}", $"{l.ScrapPct:0.##}"));
        foreach (var (k, l) in before) if (!now.ContainsKey(k)) rows.Add(new("Removed", Name(l), $"{l.Qty:0.###}", $"{l.ScrapPct:0.##}"));
        foreach (var (k, l) in now)
            if (before.TryGetValue(k, out var o) && (o.Qty != l.Qty || o.ScrapPct != l.ScrapPct))
                rows.Add(new("Changed", Name(l), $"{o.Qty:0.###} → {l.Qty:0.###}", $"{o.ScrapPct:0.##} → {l.ScrapPct:0.##}"));
        return rows;
    }

    /// <summary>Copies this part's BOM lines onto another house part (replacing its lines).</summary>
    public static int CopyTo(int fromId, int toId)
    {
        using var db = new AppDbContext();
        var lines = db.BomItems.Where(b => b.HousePartId == fromId).ToList();
        db.BomItems.RemoveRange(db.BomItems.Where(b => b.HousePartId == toId));
        foreach (var b in lines.Where(b => b.ComponentHousePartId != toId))
            db.BomItems.Add(new BomItem { HousePartId = toId, ComponentPartId = b.ComponentPartId, ComponentHousePartId = b.ComponentHousePartId, Quantity = b.Quantity, ScrapPct = b.ScrapPct, Reference = b.Reference, Note = b.Note });
        db.SaveChanges();
        return lines.Count;
    }

    /// <summary>Old "Import BOM CSV": columns parent, component, qty, scrap, reference (part numbers). Each parent's lines are replaced.</summary>
    public static string ImportCsv(string path)
    {
        var rows = CsvService.Parse(File.ReadAllText(path));
        if (rows.Count < 2) return "No rows found. The first row must be the headings: parent, component, qty, scrap, reference.";
        string Norm(string h) => new string(h.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        var head = rows[0].Select(Norm).ToList();
        int Col(params string[] names) => head.FindIndex(h => names.Contains(h));
        int cPar = Col("parent", "assembly"), cCom = Col("component", "child"), cQty = Col("qty", "quantity"), cScrap = Col("scrap", "scrappct"), cRef = Col("reference", "ref");
        if (cPar < 0 || cCom < 0) return "The CSV needs \"parent\" and \"component\" columns (part numbers).";
        using var db = new AppDbContext();
        var houses = db.HouseParts.ToList();
        var parts = db.Parts.ToList();
        var byParent = new Dictionary<int, List<BomItem>>();
        int n = 0; var missing = 0;
        foreach (var r in rows.Skip(1))
        {
            string Get(int i) => i >= 0 && i < r.Count ? r[i].Trim() : "";
            var par = houses.FirstOrDefault(h => string.Equals(h.PartNumber, Get(cPar), StringComparison.OrdinalIgnoreCase));
            var comP = parts.FirstOrDefault(p => string.Equals(p.PartNumber, Get(cCom), StringComparison.OrdinalIgnoreCase));
            var comH = comP == null ? houses.FirstOrDefault(h => string.Equals(h.PartNumber, Get(cCom), StringComparison.OrdinalIgnoreCase)) : null;
            if (par == null || (comP == null && comH == null)) { missing++; continue; }
            decimal.TryParse(Get(cQty), out var q); decimal.TryParse(Get(cScrap), out var sc);
            if (!byParent.TryGetValue(par.Id, out var list)) byParent[par.Id] = list = new();
            list.Add(new BomItem { HousePartId = par.Id, ComponentPartId = comP?.Id, ComponentHousePartId = comH?.Id, Quantity = q == 0 ? 1 : q, ScrapPct = sc, Reference = Get(cRef) });
            n++;
        }
        foreach (var (pid, list) in byParent)
        {
            db.BomItems.RemoveRange(db.BomItems.Where(b => b.HousePartId == pid));
            db.BomItems.AddRange(list);
        }
        db.SaveChanges();
        return $"Imported {n} BOM line{(n == 1 ? "" : "s")}{(missing > 0 ? $"; {missing} skipped because a part number was not found" : "")}. Columns: parent, component, qty, scrap, reference.";
    }

    /// <summary>Small pick-one dialog.</summary>
    public static T? Pick<T>(Window? owner, string title, string prompt, IEnumerable<T> items, Func<T, string> label) where T : class
    {
        var list = items.ToList();
        var w = new Window { Title = title, Width = 420, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner, ResizeMode = ResizeMode.NoResize };
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        var box = new ComboBox { ItemsSource = list.Select(label).ToList(), SelectedIndex = list.Count > 0 ? 0 : -1 };
        sp.Children.Add(box);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        T? result = null;
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80 };
        ok.Click += (_, _) => { if (box.SelectedIndex >= 0) result = list[box.SelectedIndex]; w.Close(); };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, Margin = new Thickness(8, 0, 0, 0) };
        cancel.Click += (_, _) => w.Close();
        bar.Children.Add(ok); bar.Children.Add(cancel);
        sp.Children.Add(bar);
        w.Content = sp;
        w.ShowDialog();
        return result;
    }

    /// <summary>Revision history window: list of released revisions and a comparison with the current BOM.</summary>
    public static void ShowHistory(Window? owner, int hpId, string partLabel, string currentRev)
    {
        var revs = Revisions(hpId);
        if (revs.Count == 0) { MessageBox.Show(owner!, "No revisions have been released yet. Use \"Release new revision\" to save this BOM into the history.", "Revision history"); return; }
        var w = new Window { Title = $"BOM revision history · {partLabel}", Width = 720, Height = 460, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner };
        var dock = new DockPanel { Margin = new Thickness(16) };
        var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        top.Children.Add(new TextBlock { Text = $"Current revision {currentRev}. Compare current revision with: ", VerticalAlignment = VerticalAlignment.Center });
        var box = new ComboBox { Width = 200, ItemsSource = revs.Select(r => $"Rev {r.Rev} ({r.Date:MM/dd/yyyy})").ToList() };
        top.Children.Add(box);
        DockPanel.SetDock(top, Dock.Top);
        dock.Children.Add(top);
        var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column };
        foreach (var (h, p) in new[] { ("CHANGE", "Change"), ("COMPONENT", "Component"), ("QTY", "Qty"), ("SCRAP %", "Scrap") })
            grid.Columns.Add(new DataGridTextColumn { Header = h, Binding = new System.Windows.Data.Binding(p), Width = p == "Component" ? new DataGridLength(2, DataGridLengthUnitType.Star) : new DataGridLength(1, DataGridLengthUnitType.Star) });
        var empty = new TextBlock { Text = "No differences.", Margin = new Thickness(4), Visibility = Visibility.Collapsed };
        DockPanel.SetDock(empty, Dock.Bottom);
        dock.Children.Add(empty);
        dock.Children.Add(grid);
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex < 0) return;
            var rows = Compare(hpId, revs[box.SelectedIndex]);
            grid.ItemsSource = rows;
            empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        };
        box.SelectedIndex = 0;
        w.Content = dock;
        w.ShowDialog();
    }
}
