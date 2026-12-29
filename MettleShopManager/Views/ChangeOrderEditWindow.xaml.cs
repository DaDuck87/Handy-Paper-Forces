using System;
using System.Linq;
using System.Windows;
using MettleShopManager.Data;
using MettleShopManager.Models;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MettleShopManager.Views;

public partial class ChangeOrderEditWindow : Window
{
    private readonly ChangeOrderEditViewModel _vm;

    public ChangeOrderEditWindow(int? id, int? projectId = null)
    {
        InitializeComponent();
        _vm = new ChangeOrderEditViewModel(id, projectId);
        if (id == null) _vm.AddLine();
        DataContext = _vm;
        UpdateTitle();
    }

    private void UpdateTitle() => Title = _vm.IsSaved ? _vm.Heading : "New change order";

    private void Warn(string text) => MessageBox.Show(this, text, "Change order", MessageBoxButton.OK, MessageBoxImage.Warning);

    /// <summary>Puts a cell still being typed in into the change order.</summary>
    private void Commit() { LineGrid.CommitEdit(System.Windows.Controls.DataGridEditingUnit.Row, true); }

    private bool Save()
    {
        Commit();
        var ok = _vm.Save(out var problem);
        if (problem != null) Warn(problem);
        if (ok) { UnsavedChangesGuard.MarkSaved(this); UpdateTitle(); }
        return ok;
    }

    /// <summary>After one of the customer's-answer buttons ("" = not saved, and already explained).</summary>
    private void Done(string? problem)
    {
        if (problem == null) { UnsavedChangesGuard.MarkSaved(this); UpdateTitle(); }
        else if (problem != "") Warn(problem);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!Save()) UnsavedChangesGuard.MarkDirty(this);
    }
    private void AddLine_Click(object sender, RoutedEventArgs e) => _vm.AddLine();
    private void RemoveLine_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ChangeOrderLineItem l }) { _vm.RemoveLine(l); UnsavedChangesGuard.MarkDirty(this); }
    }

    private void Approve_Click(object sender, RoutedEventArgs e) { Commit(); Done(_vm.Approve()); }

    private void Sign_Click(object sender, RoutedEventArgs e)
    {
        if (!Save()) return;
        var win = new SignatureWindow(_vm.ApprovedBy) { Owner = this };
        if (win.ShowDialog() != true) return;
        _vm.ApprovedBy = win.SignedByName;
        _vm.ApprovalMethod = "Signed here";
        _vm.ApprovedAt = DateTime.Today;
        Done(_vm.Approve(win.SignatureImage));
    }

    private void Decline_Click(object sender, RoutedEventArgs e) { Commit(); Done(_vm.Decline()); }

    private void Reopen_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsApproved && MessageBox.Show(this, $"Undo the approval? {_vm.Price:C} comes out of the contract, and the approval details are cleared.", "Undo approval",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Done(_vm.Reopen());
    }

    private void Pdf_Click(object sender, RoutedEventArgs e) => MakePdf(false);
    private void PdfEmail_Click(object sender, RoutedEventArgs e) => MakePdf(true);

    private void MakePdf(bool email)
    {
        if (!Save()) return;
        try
        {
            var path = ChangeOrderPdfBuilder.Generate(_vm.Id);
            if (!email) { Shell.Open(path); return; }
            using var db = new AppDbContext();
            var co = db.Companies.Find(1);
            var project = db.Projects.Include(p => p.Client).First(p => p.Id == _vm.SelectedProject!.Id);
            var label = DocNumbers.Label("CO", _vm.Number);
            RfqRfiPdfBuilder.Email(project.Client?.Email ?? "", $"{co?.Name} Change Order {label}: {project.Name}",
                $"Hello,\n\nAttached is Change Order {label} for {project.Name}: {_vm.Title}, {_vm.Price:C}.\n\nPlease sign and return it to approve the change.\n\nThank you,\n{co?.Name}\n{co?.Phone}", path);
        }
        catch (Exception ex) { Warn("Couldn't make the PDF: " + ex.Message); }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
