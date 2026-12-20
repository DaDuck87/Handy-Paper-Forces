using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using HandyPaperForces.Data;
using HandyPaperForces.Models;
using HandyPaperForces.Services;
using Microsoft.Win32;

namespace HandyPaperForces.Views;

/// <summary>Documents kept with a part or house part, with a type and revision on each file.</summary>
public partial class PartDocumentsPanel : UserControl
{
    private int? _partId, _housePartId;

    public PartDocumentsPanel()
    {
        InitializeComponent();
        KindBox.ItemsSource = PartDocument.Kinds;
        KindBox.SelectedIndex = 0;
        Bind(null, null, "A");
    }

    public void Bind(int? partId, int? housePartId, string revision)
    {
        _partId = partId;
        _housePartId = housePartId;
        if (string.IsNullOrWhiteSpace(RevBox.Text)) RevBox.Text = revision;
        var saved = partId != null || housePartId != null;
        SaveFirst.Visibility = saved ? Visibility.Collapsed : Visibility.Visible;
        Toolbar.IsEnabled = saved;
        Load();
    }

    private void Load()
    {
        if (_partId == null && _housePartId == null) { Grid.ItemsSource = null; return; }
        using var db = new AppDbContext();
        Grid.ItemsSource = db.PartDocuments.Where(d => (_partId != null && d.PartId == _partId) || (_housePartId != null && d.HousePartId == _housePartId))
            .OrderByDescending(d => d.AddedAt).ToList();
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Multiselect = true, Filter = "All files (*.*)|*.*" };
        if (dlg.ShowDialog() != true) return;
        using var db = new AppDbContext();
        var scope = _partId != null ? "parts" : "houseparts";
        var id = _partId ?? _housePartId ?? 0;
        foreach (var f in dlg.FileNames)
        {
            var rel = AttachmentFileService.CopyIntoStorage(scope, id, f);
            db.PartDocuments.Add(new PartDocument
            {
                PartId = _partId, HousePartId = _housePartId, Kind = KindBox.SelectedItem as string ?? "Other",
                Revision = RevBox.Text.Trim(), FileName = Path.GetFileName(f), RelativePath = rel, AddedAt = DateTime.Now,
                AddedBy = CurrentSession.CurrentUser?.Username ?? "",
            });
        }
        db.SaveChanges();
        Load();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not PartDocument d) return;
        var full = AttachmentFileService.FullPath(d.RelativePath);
        if (!File.Exists(full)) { MessageBox.Show("That file is no longer in the data folder.", "Missing file"); return; }
        Process.Start(new ProcessStartInfo(full) { UseShellExecute = true });
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not PartDocument d) return;
        if (MessageBox.Show($"Remove \"{d.FileName}\"? The stored copy is deleted from the data folder.", "Remove document",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        using var db = new AppDbContext();
        var x = db.PartDocuments.Find(d.Id);
        if (x != null) { AttachmentFileService.Delete(x.RelativePath); db.PartDocuments.Remove(x); db.SaveChanges(); }
        Load();
    }
}
