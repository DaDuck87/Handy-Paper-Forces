using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.Services;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

/// <summary>A project's Contract &amp; billing tab: change orders, stages and stage invoices.</summary>
public partial class ProjectBillingView : UserControl
{
    private ProjectEditViewModel _project = null!;
    private ProjectBillingViewModel Vm => _project.Billing;

    public ProjectBillingView() => InitializeComponent();

    public void Show(ProjectEditViewModel project)
    {
        _project = project;
        DataContext = project.Billing;
        if (!PageAccess.CanOpenRecord("Change Order")) ChangeButtons.Visibility = Visibility.Collapsed;
        if (!PageAccess.CanCreateInvoices) CreateButton.Visibility = Visibility.Collapsed;
    }

    private void Say(string text) => MessageBox.Show(Window.GetWindow(this)!, text, "Contract & billing", MessageBoxButton.OK, MessageBoxImage.Information);

    private void Commit() => BillGrid.CommitEdit(DataGridEditingUnit.Row, true);

    // Only stages can be renamed or given a value; the other lines follow the contract and the change orders.
    private void Bill_BeginningEdit(object? sender, DataGridBeginningEditEventArgs e)
    {
        if ((e.Column == LabelColumn || e.Column == ValueColumn) && e.Row.Item is BillRowItem { IsStage: false }) e.Cancel = true;
    }

    private void NewChange_Click(object sender, RoutedEventArgs e)
    {
        if (_project.SavedProjectId is not int id) { Say("Save the project first, then add change orders to it."); return; }
        OpenChange(null, id);
    }

    private void OpenChange_Click(object sender, RoutedEventArgs e) => OpenSelected();
    private void Changes_DoubleClick(object sender, MouseButtonEventArgs e) => OpenSelected();
    private void OpenSelected() { if (Vm.SelectedChange is { } c) OpenChange(c.Id, c.ProjectId); }

    private void OpenChange(int? id, int projectId)
    {
        new ChangeOrderEditWindow(id, projectId) { Owner = Window.GetWindow(this) }.ShowRecord();
        _project.RefreshFinance();
    }

    private void DeleteChange_Click(object sender, RoutedEventArgs e)
    {
        if (Vm.SelectedChange is { } c && ChangeOrdersView.DeleteAsk(c)) _project.RefreshFinance();
    }

    private void AddStage_Click(object sender, RoutedEventArgs e)
    {
        Commit();
        Vm.AddStage();
        UnsavedChangesGuard.MarkDirty(this);
    }

    private void RemoveStage_Click(object sender, RoutedEventArgs e)
    {
        Commit();
        if (Vm.SelectedRow is not { } r) { Say("Click the stage to remove first."); return; }
        if (Vm.RemoveStage(r) is string problem) Say(problem);
        else UnsavedChangesGuard.MarkDirty(this);
    }

    private void BillAll_Click(object sender, RoutedEventArgs e) { Commit(); Vm.BillEverything(); }
    private void ClearBill_Click(object sender, RoutedEventArgs e) { Commit(); Vm.ClearBill(); }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        Commit();
        if (string.IsNullOrWhiteSpace(_project.Name)) { Say("Give the project a name first."); return; }
        _project.CreateBill();
    }
}
