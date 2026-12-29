using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using MettleShopManager.Data;

namespace MettleShopManager.Services;

/// <summary>
/// Who else has the same record open (several PCs sharing one data folder). Every edit window
/// (…EditWindow) with a saved record leaves a small file in &lt;data folder&gt;\sessions\records while it is
/// open, held open the same way as <see cref="SessionPresence"/> so a crashed PC's file is cleaned up.
/// When Save is clicked and someone else has that record open, the person is told who and asked to
/// confirm before saving (whoever saves last replaces the other's changes).
/// </summary>
public static class RecordPresence
{
    private static readonly Dictionary<Window, (string Key, FileStream File)> _open = new();

    /// <summary>Hooks every window in the program (called once at start-up).</summary>
    public static void Install()
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) => { if (s is Window w) Opened(w); }));
        // Class handlers run before the button's own Click handler, so a "Cancel" here stops the save.
        EventManager.RegisterClassHandler(typeof(Button), ButtonBase.ClickEvent, new RoutedEventHandler(SaveClicked));
    }

    private static string Folder
    {
        get
        {
            var f = Path.Combine(AppDbContext.DataFolder, "sessions", "records");
            Directory.CreateDirectory(f);
            return f;
        }
    }

    /// <summary>"ProjectEditWindow-12": the window type plus the record id its view model edits (its _id field).</summary>
    private static string? KeyOf(Window w)
    {
        if (!w.GetType().Name.EndsWith("EditWindow")) return null;
        var vm = w.DataContext;
        if (vm == null) return null;
        var f = vm.GetType().GetField("_id", BindingFlags.Instance | BindingFlags.NonPublic);
        var v = f?.GetValue(vm);
        int id = v switch { int i => i, _ => 0 };
        return id > 0 ? $"{w.GetType().Name}-{id}" : null;
    }

    private static void Opened(Window w)
    {
        try
        {
            if (_open.ContainsKey(w)) return;
            var key = KeyOf(w);
            if (key == null) return;
            var path = Path.Combine(Folder, $"{key}__{AppDbContext.SessionId}-{_open.Count}-{Environment.TickCount64}.open");
            var fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read, 4096, FileOptions.DeleteOnClose);
            var text = $"{AppDbContext.MachineName}\n{AppDbContext.CurrentUserName}\n{w.Title}\n{DateTime.Now:o}\n";
            var bytes = System.Text.Encoding.UTF8.GetBytes(text);
            fs.Write(bytes, 0, bytes.Length);
            fs.Flush(true);
            _open[w] = (key, fs);
            w.Closed += (_, _) =>
            {
                if (_open.Remove(w, out var e)) try { e.File.Dispose(); } catch { }
            };
        }
        catch { /* a courtesy -- never block the program */ }
    }

    /// <summary>Everyone else who has this record open right now: (user, PC, window title, since).</summary>
    public static List<(string User, string Machine, string Area, DateTime Since)> Others(string key, FileStream? mine)
    {
        var list = new List<(string, string, string, DateTime)>();
        try
        {
            foreach (var f in Directory.GetFiles(Folder, key + "__*.open"))
            {
                if (mine != null && string.Equals(f, mine.Name, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using (new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                    try { File.Delete(f); } catch { }   // left over from a closed or crashed copy
                }
                catch (IOException)
                {
                    try
                    {
                        using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var r = new StreamReader(s);
                        var machine = r.ReadLine() ?? "";
                        var user = r.ReadLine() ?? "";
                        var area = r.ReadLine() ?? "";
                        DateTime.TryParse(r.ReadLine(), null, System.Globalization.DateTimeStyles.RoundtripKind, out var since);
                        list.Add((user, machine, area, since));
                    }
                    catch { }
                }
                catch { }
            }
        }
        catch { }
        return list;
    }

    private static void SaveClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not Button b || b.Content is not string label) return;
            var t = label.Trim();
            // Save, Save client, Save sheet, Save PDF (saves first)... but not "Save as template".
            if (!t.StartsWith("Save") || t.StartsWith("Save as")) return;
            var w = Window.GetWindow(b);
            if (w == null || !_open.TryGetValue(w, out var mine)) return;
            var others = Others(mine.Key, mine.File);
            if (others.Count == 0) return;
            if (!Confirm(w, others)) e.Handled = true;   // stops the window's own Save
        }
        catch { }
    }

    private static bool Confirm(Window owner, List<(string User, string Machine, string Area, DateTime Since)> others)
    {
        static string Who((string User, string Machine, string Area, DateTime Since) o)
        {
            var machine = o.Machine.Equals(AppDbContext.MachineName, StringComparison.OrdinalIgnoreCase) ? "another window on this PC" : o.Machine;
            var name = string.IsNullOrWhiteSpace(o.User) ? machine : $"{o.User} ({machine})";
            return $"{name} is working in \"{o.Area}\"" + (o.Since != default ? $" (open since {o.Since:h:mm tt})" : "");
        }
        var names = string.Join(" and ", others.Select(o => string.IsNullOrWhiteSpace(o.User) ? "them" : o.User).Distinct());
        var win = new Window
        {
            Title = "Someone else is in this record", Width = 460, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner,
        };
        win.SetResourceReference(Control.BackgroundProperty, "BgBrush");
        var root = new StackPanel { Margin = new Thickness(20) };
        foreach (var o in others)
            root.Children.Add(new TextBlock { Text = Who(o) + ".", TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
        root.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 12),
            Text = $"Please confirm with {names} that it's safe to save. Whoever saves last replaces the other person's changes.",
        });
        var bar = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Cancel", IsCancel = true, IsDefault = true };
        var ok = new Button { Content = "Confirm save", Margin = new Thickness(8, 0, 0, 0) };
        ok.SetResourceReference(FrameworkElement.StyleProperty, "AccentButton");
        ok.Click += (_, _) => win.DialogResult = true;
        bar.Children.Add(cancel); bar.Children.Add(ok);
        root.Children.Add(bar);
        win.Content = root;
        return win.ShowDialog() == true;
    }
}
