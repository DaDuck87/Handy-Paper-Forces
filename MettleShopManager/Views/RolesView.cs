using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;

namespace MettleShopManager.Views;

/// <summary>Team > Roles (Admin only): name roles and choose the pages each one can open.</summary>
public class RolesView : UserControl
{
    private readonly DataGrid _grid = new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single,
        HeadersVisibility = DataGridHeadersVisibility.Column, Margin = new Thickness(0, 10, 0, 0),
    };

    private sealed record Row(int Id, string Name, string PagesText, int Users, string Notes);

    public RolesView()
    {
        var root = new DockPanel { Margin = new Thickness(24, 20, 24, 20) };
        var head = new StackPanel();
        DockPanel.SetDock(head, Dock.Top);
        head.Children.Add(new TextBlock { Text = "Roles", FontSize = 24, FontWeight = FontWeights.Bold });
        head.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 8),
            Text = "Name a role and tick the pages it can open. Give each user a role under Team > Users. "
                 + "Admin is built in: it opens every page and is the only role that manages users, roles and backups.",
        });
        var bar = new WrapPanel();
        var add = new Button { Content = "+ New role" }; add.SetResourceReference(StyleProperty, "AccentButton");
        var edit = new Button { Content = "Edit" };
        var del = new Button { Content = "Delete" };
        add.Click += (_, _) => Edit(null);
        edit.Click += (_, _) => { if (_grid.SelectedItem is Row r) Edit(r.Id); };
        del.Click += (_, _) => { if (_grid.SelectedItem is Row r) Delete(r); };
        _grid.MouseDoubleClick += (_, _) => { if (_grid.SelectedItem is Row r) Edit(r.Id); };
        bar.Children.Add(add); bar.Children.Add(edit); bar.Children.Add(del);
        head.Children.Add(bar);
        root.Children.Add(head);

        _grid.Columns.Add(new DataGridTextColumn { Header = "Role", Binding = new System.Windows.Data.Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Pages it can open", Binding = new System.Windows.Data.Binding("PagesText"), Width = new DataGridLength(4, DataGridLengthUnitType.Star) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Users", Binding = new System.Windows.Data.Binding("Users"), Width = new DataGridLength(0.5, DataGridLengthUnitType.Star) });
        root.Children.Add(_grid);
        Content = root;
        Load();
    }

    private void Load()
    {
        using var db = new AppDbContext();
        var users = db.Users.Where(u => u.Active).Select(u => u.Role).ToList();
        _grid.ItemsSource = db.AppRoles.ToList()
            .OrderBy(r => r.Name == PageAccess.AdminRole ? 0 : 1).ThenBy(r => r.Name)
            .Select(r => new Row(r.Id, r.Name, Describe(r), users.Count(u => u == r.Name), r.Notes)).ToList();
    }

    private static string Describe(AppRole r)
    {
        if (r.Name == PageAccess.AdminRole) return "Every page (built in)";
        var keys = PageAccess.Split(r.Pages);
        if (keys.Count == 0) return "Dashboard only";
        var all = PageAccess.All.Where(p => keys.Contains(p.Key)).ToList();
        if (all.Count == PageAccess.All.Length) return "Every page except user accounts, roles and backups";
        return string.Join(", ", all.GroupBy(p => p.Section).Select(g => g.Count() == PageAccess.All.Count(p => p.Section == g.Key) ? g.Key + " (all)" : g.Key + ": " + string.Join(", ", g.Select(p => p.Title))));
    }

    private void Edit(int? id)
    {
        if (!CurrentSession.RequireAdmin("manage roles")) return;
        AppRole role;
        using (var db = new AppDbContext()) role = id is int i ? db.AppRoles.Find(i) ?? new AppRole() : new AppRole();
        if (role.Name == PageAccess.AdminRole)
        {
            MessageBox.Show("Admin is built in: it always opens every page, so there's nothing to change.", "Roles", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var w = new RoleEditWindow(role) { Owner = Window.GetWindow(this) };
        if (w.ShowDialog() == true) { PageAccess.Reset(); Load(); }
    }

    private void Delete(Row r)
    {
        if (!CurrentSession.RequireAdmin("delete roles")) return;
        if (r.Name is PageAccess.AdminRole or PageAccess.StandardRole)
        {
            MessageBox.Show($"{r.Name} is built in and can't be deleted.", "Roles", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        using var db = new AppDbContext();
        int inUse = db.Users.Count(u => u.Role == r.Name);
        var msg = inUse > 0
            ? $"Delete the role \"{r.Name}\"? {inUse} user(s) have it; they'll move to Standard."
            : $"Delete the role \"{r.Name}\"?";
        if (MessageBox.Show(msg, "Delete role", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        foreach (var u in db.Users.Where(u => u.Role == r.Name)) u.Role = PageAccess.StandardRole;
        var e = db.AppRoles.Find(r.Id);
        if (e != null) db.AppRoles.Remove(e);
        db.SaveChanges();
        PageAccess.Reset();
        Load();
    }
}

/// <summary>Name a role and tick the pages it can open, grouped by sidebar section.</summary>
public class RoleEditWindow : Window
{
    private readonly AppRole _role;
    private readonly TextBox _name = new() { Margin = new Thickness(0, 0, 0, 10) };
    private readonly TextBox _notes = new() { Margin = new Thickness(0, 0, 0, 10) };
    private readonly Dictionary<string, CheckBox> _boxes = new();

    public RoleEditWindow(AppRole role)
    {
        _role = role;
        Title = role.Id == 0 ? "New role" : "Edit role";
        Width = 560; Height = 720; MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "BgBrush");
        _name.Text = role.Name;
        _notes.Text = role.Notes;
        var have = PageAccess.Split(role.Pages);

        var dock = new DockPanel { Margin = new Thickness(20) };
        var top = new StackPanel();
        DockPanel.SetDock(top, Dock.Top);
        top.Children.Add(new Label { Content = "Role name" });
        top.Children.Add(_name);
        top.Children.Add(new Label { Content = "Notes (optional)" });
        top.Children.Add(_notes);
        top.Children.Add(new TextBlock { Text = "Pages this role can open (the dashboard is always open):", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 4, 0, 6) });
        dock.Children.Add(top);

        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        var all = new Button { Content = "Tick all" };
        var none = new Button { Content = "Clear all" };
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        var save = new Button { Content = "Save", IsDefault = true };
        save.SetResourceReference(StyleProperty, "AccentButton");
        all.Click += (_, _) => { foreach (var b in _boxes.Values) b.IsChecked = true; };
        none.Click += (_, _) => { foreach (var b in _boxes.Values) b.IsChecked = false; };
        save.Click += (_, _) => Save();
        buttons.Children.Add(all); buttons.Children.Add(none); buttons.Children.Add(cancel); buttons.Children.Add(save);
        dock.Children.Add(buttons);

        var list = new StackPanel();
        foreach (var section in PageAccess.All.GroupBy(p => p.Section))
        {
            var head = new CheckBox { Content = section.Key, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 8, 0, 2), IsThreeState = false };
            var kids = new List<CheckBox>();
            foreach (var p in section)
            {
                var cb = new CheckBox { Content = p.Title, Margin = new Thickness(22, 2, 0, 2), IsChecked = have.Contains(p.Key) };
                _boxes[p.Key] = cb;
                kids.Add(cb);
            }
            head.IsChecked = kids.All(k => k.IsChecked == true);
            head.Click += (_, _) => { foreach (var k in kids) k.IsChecked = head.IsChecked == true; };
            foreach (var k in kids) k.Click += (_, _) => head.IsChecked = kids.All(x => x.IsChecked == true);
            list.Children.Add(head);
            foreach (var k in kids) list.Children.Add(k);
        }
        dock.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = dock;
    }

    private void Save()
    {
        if (!CurrentSession.RequireAdmin("manage roles")) return;
        var name = (_name.Text ?? "").Trim();
        if (name.Length == 0) { MessageBox.Show("Give the role a name.", Title); return; }
        if (string.Equals(name, PageAccess.AdminRole, StringComparison.OrdinalIgnoreCase)) { MessageBox.Show("Admin is the built-in role; pick another name.", Title); return; }
        using var db = new AppDbContext();
        if (db.AppRoles.Any(r => r.Id != _role.Id && r.Name.ToLower() == name.ToLower())) { MessageBox.Show("There's already a role with that name.", Title); return; }
        var e = _role.Id == 0 ? new AppRole() : db.AppRoles.Find(_role.Id) ?? new AppRole();
        var oldName = e.Name;
        if (oldName == PageAccess.StandardRole && name != oldName) { MessageBox.Show("Standard is built in and keeps its name (you can still change its pages).", Title); return; }
        e.Name = name;
        e.Notes = (_notes.Text ?? "").Trim();
        e.Pages = string.Join(",", _boxes.Where(b => b.Value.IsChecked == true).Select(b => b.Key));
        if (e.Id == 0) db.AppRoles.Add(e);
        // Renaming a role keeps its users on it.
        if (oldName.Length > 0 && oldName != name)
            foreach (var u in db.Users.Where(u => u.Role == oldName)) u.Role = name;
        db.SaveChanges();
        DialogResult = true;
    }
}
