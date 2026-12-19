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
        _vm.Save();
        HeaderText.Text = "Edit time estimate";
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
