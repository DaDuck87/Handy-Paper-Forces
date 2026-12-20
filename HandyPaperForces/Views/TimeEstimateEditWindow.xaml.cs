using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using HandyPaperForces.ViewModels;

namespace HandyPaperForces.Views;

public partial class TimeEstimateEditWindow : Window
{
    private readonly TimeEstimateEditViewModel _vm;

    private Point _dragStartPoint;
    private TimeEstimateItemEditViewModel? _draggedItem;

    public TimeEstimateEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new TimeEstimateEditViewModel(id);
        DataContext = _vm;
        Title = id == null ? "New time estimate" : "Edit time estimate";
        HeaderText.Text = Title;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_vm.Name))
        {
            MessageBox.Show("Estimate name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!_vm.Save()) return;
        HeaderText.Text = "Edit time estimate";
    }

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var c = _vm.Calc;
            var lines = new System.Collections.Generic.List<HandyPaperForces.Services.EstimatePrintLine>();
            if (c.Enabled)
                lines.AddRange(c.Lines.Select(l => new HandyPaperForces.Services.EstimatePrintLine(l.Group, l.Name,
                    string.IsNullOrWhiteSpace(l.Status) ? l.Note : l.Status, l.MinEach, l.QtyPer, l.ScalesBy, l.Included, l.Qty, l.Minutes)));
            lines.AddRange(_vm.Items.Select(i => new HandyPaperForces.Services.EstimatePrintLine(
                string.IsNullOrWhiteSpace(i.Group) ? "Added components" : i.Group, i.Name, "", i.MinutesPerUnit, 1, "Manual", true, i.Quantity, i.TotalMinutes)));
            var inputs = c.Enabled
                ? $"Panel {c.Width:0.##}\" × {c.Height:0.##}\" · Single {c.QtySingle:0.##} (×{c.MultSingle:0.##}) · Double {c.QtyDouble:0.##} (×{c.MultDouble:0.##}) · Triple {c.QtyTriple:0.##} (×{c.MultTriple:0.##}) · Units {c.Units:0.##} · Panels {c.Panels:0.##} · Structures {c.Structures:0.##}"
                : null;
            var path = HandyPaperForces.Services.TimeEstimatePdfBuilder.Generate(_vm.Name, _vm.Date, c.Enabled ? c.SelectedSystem?.Name : null, inputs, lines,
                c.Enabled ? c.ShopHours : 8, c.Enabled ? c.Workers : _vm.CrewSize, _vm.TotalCost);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (System.Exception ex) { MessageBox.Show(this, "Couldn't make the PDF: " + ex.Message, "Time estimate", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    // ---- Drag-and-drop reordering of estimate line items ----

    private void ItemsGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
        _draggedItem = GetRowItemAtPoint(e.GetPosition(ItemsGrid));
    }

    private void ItemsGrid_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _draggedItem == null) return;

        var pos = e.GetPosition(null);
        var diff = _dragStartPoint - pos;
        if (System.Math.Abs(diff.X) < SystemParameters.MinimumHorizontalDragDistance &&
            System.Math.Abs(diff.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        DragDrop.DoDragDrop(ItemsGrid, _draggedItem, DragDropEffects.Move);
        _draggedItem = null;
    }

    private void ItemsGrid_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(typeof(TimeEstimateItemEditViewModel))) return;

        var dragged = (TimeEstimateItemEditViewModel)e.Data.GetData(typeof(TimeEstimateItemEditViewModel))!;
        var target = GetRowItemAtPoint(e.GetPosition(ItemsGrid));
        if (target == null || ReferenceEquals(target, dragged)) return;

        int oldIndex = _vm.Items.IndexOf(dragged);
        int newIndex = _vm.Items.IndexOf(target);
        if (oldIndex < 0 || newIndex < 0) return;

        _vm.Items.Move(oldIndex, newIndex);
        _vm.Renumber();
    }

    private TimeEstimateItemEditViewModel? GetRowItemAtPoint(Point point)
    {
        var element = ItemsGrid.InputHitTest(point) as DependencyObject;
        while (element != null && element is not DataGridRow)
            element = VisualTreeHelper.GetParent(element);
        return (element as DataGridRow)?.Item as TimeEstimateItemEditViewModel;
    }
}
