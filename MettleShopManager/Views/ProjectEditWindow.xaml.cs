using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class ProjectEditWindow : Window
{
    private readonly ProjectEditViewModel _vm;
    private readonly bool _showMoney = MettleShopManager.Services.PageAccess.CanSeeProjectMoney;

    public ProjectEditWindow(int? id)
    {
        InitializeComponent();
        _vm = new ProjectEditViewModel(id);
        DataContext = _vm;
        BillingPanel.Show(_vm);
        UpdateTitle();
        if (!_showMoney)
            FinancialsTab.Visibility = ActualsPanel.Visibility = CrewTotalCostColumn.Visibility = CrewRateColumn.Visibility = CrewCostColumn.Visibility = Visibility.Collapsed;

        if (!MettleShopManager.Services.PageAccess.CanManageTime) CrewTab.Visibility = Visibility.Collapsed;
        if (!MettleShopManager.Services.PageAccess.CanOpenDocumentFolders) FolderButton.Visibility = Visibility.Collapsed;
        if (!MettleShopManager.Services.PageAccess.CanSeeProjectPrice)
            EstimateTab.Visibility = BillingTab.Visibility = ContractPanel.Visibility = Visibility.Collapsed;

        _vm.TasksChanged += () => { Gantt.Render(_vm.Tasks); Summarize(); };
        Gantt.AllowEditing = true;
        Gantt.FitToView = true;   // whole schedule fits the page width, every row shown (no scroll bars)
        // The task list and chart are no wider than 1150 (centered), so they don't stretch across a wide screen.
        if (Gantt.Parent is FrameworkElement schedulePanel)
            schedulePanel.SizeChanged += (_, e) =>
            {
                var w = Math.Max(400, Math.Min(1150, e.NewSize.Width - 4));
                if (Math.Abs(Gantt.Width - w) > 1 || double.IsNaN(Gantt.Width)) { Gantt.Width = w; TaskGrid.Width = w; }
            };
        _vm.UserEdited += () => MettleShopManager.Services.UnsavedChangesGuard.MarkDirty(this);
        _vm.Saved += () => MettleShopManager.Services.UnsavedChangesGuard.MarkSaved(this);
        Gantt.TasksEdited += () => _vm.AfterGanttEdit();
        // Click a bar: open that task's details.
        Gantt.BarClicked += row =>
        {
            if (row.Source is not ProjectTaskViewModel t) return;
            _vm.SelectedTask = t;
            if (_vm.EditTaskCommand.CanExecute(null)) _vm.EditTaskCommand.Execute(null);
        };
        _vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ProjectEditViewModel.Finance)) RefreshMoney(); };
        Gantt.Render(_vm.Tasks);
        Summarize();
        try
        {
            using var db = new MettleShopManager.Data.AppDbContext();
            TimeEmployeeBox.ItemsSource = db.Employees.Where(e => e.Active).OrderBy(e => e.Name).ToList();
            TimeEmployeeBox.SelectedIndex = 0;
        }
        catch { }
        TimeDateBox.SelectedDate = System.DateTime.Today;
        RefreshMoney();

        if (_vm.IsSaved)
            WorkOrdersHost.Content = new WorkOrdersView(_vm.SavedProjectId);
    }

    private void UpdateTitle()
    {
        var label = _vm.IsSaved ? $"PRJ:{_vm.Number} {_vm.Name}" : "New project";
        HeaderText.Text = label;
        Title = _vm.IsSaved ? $"Project: {label}" : "New project";
    }

    private void RefreshMoney()
    {
        if (_showMoney) Money.Show(_vm.Finance, _vm.Name);
        var f = _vm.Finance;
        CrewGrid.ItemsSource = f?.Crew.OrderByDescending(c => c.Date).ToList();
        CrewTotalsGrid.ItemsSource = f?.Crew.GroupBy(c => c.Employee)
            .Select(g => new Services.CrewTotalRow { Employee = g.Key, Hours = g.Sum(x => x.Hours), Cost = g.Sum(x => x.Cost) })
            .OrderByDescending(r => r.Hours).ToList();
        if (f != null)
            CrewSummary.Text = !_showMoney ? $"{f.LaborHours:0.##} hours. Time-clock hours on this project and its work orders." : $"{f.LaborHours:0.##} hours · {f.LaborCost:C} labor cost. Time-clock hours on this project and its work orders, costed at the job labor rates (Settings > General).";
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source != Tabs) return;
        if (Tabs.SelectedIndex >= 1 && _vm.IsSaved) _vm.RefreshFinance();
    }

    /// <summary>Double-click opens the task window, except on cells that are edited right in the list.</summary>
    private void Tasks_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        for (DependencyObject? d = e.OriginalSource as DependencyObject; d != null; d = d is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D ? System.Windows.Media.VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
        {
            if (d is System.Windows.Controls.Primitives.DataGridColumnHeader || d is System.Windows.Controls.Primitives.ScrollBar) return;
            if (d is DataGridCell cell) { if (!cell.Column.IsReadOnly && cell.Column is not DataGridTemplateColumn) return; break; }
            if (d is DatePicker || d is ComboBox) return;
        }
        if (_vm.EditTaskCommand.CanExecute(null)) _vm.EditTaskCommand.Execute(null);
    }

    private bool _listEditQueued;
    /// <summary>After a change in the task list, linked tasks and phases follow (once the edit has gone in).</summary>
    private void QueueListEdit()
    {
        if (_listEditQueued) return;
        _listEditQueued = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _listEditQueued = false;
            // A task just marked done asks when it actually finished (the rest of the shop moves up from then).
            foreach (var t in _vm.Tasks.ToList()) FinishTimeWindow.AskIfNeeded(this, t);
            _vm.AfterListEdit();
        }), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void Tasks_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction == DataGridEditAction.Commit) QueueListEdit();
    }

    private void TaskDate_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (e.RemovedItems.Count == 0 || sender is not DatePicker dp || !(dp.IsKeyboardFocusWithin || dp.IsMouseOver || dp.IsDropDownOpen)) return;
        QueueListEdit();
    }

    private void TaskStatus_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (e.RemovedItems.Count == 0 || sender is not ComboBox cb || !(cb.IsKeyboardFocusWithin || cb.IsMouseOver || cb.IsDropDownOpen)) return;
        if (cb.DataContext is ProjectTaskViewModel t && t.Status == "Done" && t.PercentComplete < 100) t.PercentComplete = 100;
        QueueListEdit();
    }

    private bool Validate()
    {
        if (string.IsNullOrWhiteSpace(_vm.Name))
        {
            MessageBox.Show("Project name is required.", "Missing info", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        return true;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!Validate()) return;
        if (!_vm.Save()) return;
        UpdateTitle();

        if (WorkOrdersHost.Content == null && _vm.IsSaved)
            WorkOrdersHost.Content = new WorkOrdersView(_vm.SavedProjectId);
    }

    private async void GanttPdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await Gantt.ExportPdf(string.IsNullOrWhiteSpace(_vm.Name) ? "Project schedule" : $"PRJ:{_vm.Number} {_vm.Name}",
                $"Schedule as of {DateTime.Today:MM/dd/yyyy}" + (_vm.SelectedClient != null ? $" · {_vm.SelectedClient.Name}" : ""));
            MettleShopManager.Services.Shell.Open(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Couldn't make the PDF: " + ex.Message, "Gantt PDF", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_vm.SavedProjectId is not int pid) { MessageBox.Show(this, "Save the project first.", "Documents folder"); return; }
            var folder = Data.AppDbContext.ProjectFolder(pid, null);
            foreach (var k in Data.AppDbContext.ProjectFileKinds) System.IO.Directory.CreateDirectory(System.IO.Path.Combine(folder, k));
            MettleShopManager.Services.Shell.Open(folder);
        }
        catch (Exception ex) { MessageBox.Show("Could not open the folder: " + ex.Message, "Documents folder"); }
    }

    private void GanttPrint_Click(object sender, RoutedEventArgs e) => Gantt.Print(_vm.Name);

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        try { DialogResult = true; }
        catch (InvalidOperationException) { Close(); }
    }

    private void AddTime_Click(object sender, RoutedEventArgs e)
    {
        if (!MettleShopManager.Services.PageAccess.CanManageTime) return;
        if (!_vm.IsSaved) { MessageBox.Show(this, "Save this project first, then you can add employee time to it.", "Add time"); return; }
        if (TimeEmployeeBox.SelectedItem is not MettleShopManager.Models.Employee emp ||
            !decimal.TryParse(TimeHoursBox.Text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.CurrentCulture, out var h) || h <= 0)
        {
            MessageBox.Show(this, "Pick an employee and enter the hours worked.", "Add time", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var day = (TimeDateBox.SelectedDate ?? System.DateTime.Today).Date;
        var problem = MettleShopManager.Services.TimeChangeService.RequestAdd(new MettleShopManager.Services.TimeValues(
            emp.Id, day.AddHours(8), day.AddHours(8), h, null, _vm.SavedProjectId, TimeNoteBox.Text.Trim()));
        if (problem != null) { MessageBox.Show(this, problem, "Add time", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        TimeHoursBox.Text = ""; TimeNoteBox.Text = "";
        MessageBox.Show(this, MettleShopManager.Services.TimeChangeService.SentText, "Add time", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // ---- Task templates (old Tasks & Gantt "Use as template..." / "Save as template") ----
    private record TemplateSource(string Label, System.Func<string> Json);

    private void UseTemplate_Click(object sender, RoutedEventArgs e)
    {
        var sources = new System.Collections.Generic.List<TemplateSource>();
        using (var db = new MettleShopManager.Data.AppDbContext())
        {
            var withTasks = db.ProjectTasks.Select(t => t.ProjectId).Distinct().ToList();
            foreach (var p in db.Projects.Where(p => withTasks.Contains(p.Id) && p.Id != (_vm.SavedProjectId ?? 0)).OrderBy(p => p.Name).ToList())
            {
                var pid = p.Id;
                sources.Add(new TemplateSource($"Project: {p.Name}", () => MettleShopManager.Services.TaskTemplateService.FromProject(pid)));
            }
        }
        foreach (var t in MettleShopManager.Services.TaskTemplateService.All())
        {
            var json = t.TasksJson;
            sources.Insert(0, new TemplateSource($"Saved template: {t.Name}" + (string.IsNullOrWhiteSpace(t.SavedFrom) ? "" : $" (from {t.SavedFrom})"), () => json));
        }
        if (sources.Count == 0) { MessageBox.Show(this, "There are no saved templates or other projects with tasks yet.", "Use as template"); return; }
        var pick = MettleShopManager.Services.BomTools.Pick(this, "Use as template",
            "Copy the phases and tasks from which project or saved template? They are added alongside anything already here, shifted to this project's start date, with status reset to Not started.",
            sources, s => s.Label);
        if (pick == null) return;
        var tasks = MettleShopManager.Services.TaskTemplateService.Instantiate(pick.Json(), _vm.StartDate);
        if (tasks.Count == 0) { MessageBox.Show(this, "That template has no tasks to copy.", "Use as template"); return; }
        _vm.AppendTasks(tasks);
        MessageBox.Show(this, $"Copied {tasks.Count} task(s). Click Save to keep them.", "Use as template", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void SaveTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Tasks.Count == 0) { MessageBox.Show(this, "This project has no tasks yet to save as a template.", "Save as template"); return; }
        var w = new Window { Title = "Save as template", Width = 420, SizeToContent = SizeToContent.Height, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = "Template name (pick one or type your own):", Margin = new Thickness(0, 0, 0, 8) });
        var names = MettleShopManager.Services.TaskTemplateService.Presets.Concat(MettleShopManager.Services.TaskTemplateService.All().Select(t => t.Name)).Distinct().ToList();
        var box = new ComboBox { IsEditable = true, ItemsSource = names, Text = names[0] };
        sp.Children.Add(box);
        string? name = null;
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var ok = new Button { Content = "Save", IsDefault = true, MinWidth = 80 };
        ok.Click += (_, _) => { name = (box.Text ?? "").Trim(); w.Close(); };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, Margin = new Thickness(8, 0, 0, 0) };
        bar.Children.Add(ok); bar.Children.Add(cancel); sp.Children.Add(bar); w.Content = sp;
        w.ShowDialog();
        if (string.IsNullOrWhiteSpace(name)) return;
        if (MettleShopManager.Services.TaskTemplateService.All().Any(t => t.Name == name) &&
            MessageBox.Show(this, $"A template named \"{name}\" already exists. Replace it with this project's current tasks?", "Save as template",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        MettleShopManager.Services.TaskTemplateService.Save(name!, _vm.Name, MettleShopManager.Services.TaskTemplateService.Serialize(_vm.Tasks.ToList()));
        MessageBox.Show(this, $"Saved this project's tasks as the \"{name}\" template.", "Save as template", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void DeleteTemplate_Click(object sender, RoutedEventArgs e)
    {
        var all = MettleShopManager.Services.TaskTemplateService.All();
        if (all.Count == 0) { MessageBox.Show(this, "There are no saved templates.", "Delete a template"); return; }
        var t = MettleShopManager.Services.BomTools.Pick(this, "Delete a template", "Delete which saved template? This cannot be undone.", all, x => x.Name);
        if (t == null) return;
        if (MessageBox.Show(this, $"Delete the \"{t.Name}\" template?", "Delete a template", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
            MettleShopManager.Services.TaskTemplateService.Delete(t.Id);
    }

    /// <summary>Old Tasks &amp; Gantt header: task count, % complete (by length), critical path count, planned finish, and late / blocked notices.</summary>
    private void Summarize()
    {
        var work = _vm.Tasks.Where(t => !t.IsPhase).ToList();
        if (work.Count == 0) { ScheduleSummary.Text = ""; ScheduleWarnings.Text = ""; return; }
        var crit = GanttBuilder.CriticalSet(_vm.Tasks.ToList());
        decimal total = work.Sum(t => (decimal)Math.Max(1, t.DurationDays)), done = work.Sum(t => Math.Max(1, t.DurationDays) * (t.Status == "Done" ? 100 : t.PercentComplete) / 100m);
        ScheduleSummary.Text = $"{work.Count} tasks · {(total > 0 ? Math.Round(done / total * 100) : 0)}% complete · {crit.Count(t => !t.IsPhase)} on the critical path · planned finish {work.Max(t => t.EndDate):MM/dd/yyyy}";
        var late = work.Where(t => t.IsLate).Select(t => t.Name).ToList();
        var blocked = work.Where(t => t.Status == "Blocked").Select(t => t.Name).ToList();
        ScheduleWarnings.Text = string.Join("   ", new[]
        {
            late.Count > 0 ? $"{late.Count} late task{(late.Count == 1 ? "" : "s")}: {string.Join(", ", late)}." : "",
            blocked.Count > 0 ? $"Blocked: {string.Join(", ", blocked)}." : "",
        }.Where(x => x.Length > 0));
    }
}
