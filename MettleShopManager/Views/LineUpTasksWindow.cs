using System;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Models;

namespace MettleShopManager.Views;

/// <summary>Asks when the remaining work should start (date and time) for "Line up tasks".</summary>
public class LineUpTasksWindow : Window
{
    private readonly DatePicker _date = new() { SelectedDate = ShopCalendar.NextWorkDay(DateTime.Today.AddDays(1)), Margin = new Thickness(0, 0, 0, 8) };
    private readonly TextBox _time = new() { Text = DateTime.Today.Add(ShopCalendar.Open).ToString("h:mm tt"), Margin = new Thickness(0, 0, 0, 8) };
    private readonly CheckBox _useHours = new()
    {
        IsChecked = true, Margin = new Thickness(0, 4, 0, 8),
        Content = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Use each task's estimated hours as its length, so the next task starts in the same day where the last one ends (e.g. a 2.75 h task, then 3.25 h of the next one fills a 6 h day)." },
    };
    public DateTime Start { get; private set; }
    public bool UseEstimatedHours { get; private set; }

    public LineUpTasksWindow()
    {
        Title = "Line up tasks";
        Width = 460; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "BgBrush");
        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
            Text = "Every task that isn't finished (under 100%) is lined up back to back from this start, following its links, " +
                   "shop hours and days off. Gaps between tasks are closed. Finished tasks stay where they are. Nothing is saved until you click Save.",
        });
        root.Children.Add(new Label { Content = "Start the remaining work on" });
        root.Children.Add(_date);
        root.Children.Add(new Label { Content = "At (time)" });
        root.Children.Add(_time);
        root.Children.Add(_useHours);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        var ok = new Button { Content = "Line up", IsDefault = true };
        ok.SetResourceReference(StyleProperty, "AccentButton");
        ok.Click += (_, _) =>
        {
            if (_date.SelectedDate is not DateTime d) { MessageBox.Show("Pick a start date.", Title); return; }
            if (!DateTime.TryParse(_time.Text, out var t)) { MessageBox.Show("Enter a time like 8:00 AM.", Title); return; }
            Start = d.Date + t.TimeOfDay;
            UseEstimatedHours = _useHours.IsChecked == true;
            DialogResult = true;
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        root.Children.Add(buttons);
        Content = root;
    }
}
