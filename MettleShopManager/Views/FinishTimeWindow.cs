using System;
using System.Windows;
using System.Windows.Controls;
using MettleShopManager.Models;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

/// <summary>Asks when a task actually finished, so the tasks after it (in every project sharing the shop) can move up.</summary>
public class FinishTimeWindow : Window
{
    private readonly DatePicker _date = new() { Margin = new Thickness(0, 0, 0, 8) };
    private readonly TextBox _time = new() { Margin = new Thickness(0, 0, 0, 8) };
    public DateTime Finished { get; private set; }

    public FinishTimeWindow(string taskName, DateTime suggested)
    {
        Title = "Task finished";
        Width = 420; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "BgBrush");
        _date.SelectedDate = suggested.Date;
        _time.Text = suggested.ToString("h:mm tt");
        var root = new StackPanel { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
            Text = $"When did \"{taskName}\" finish? The tasks after it, in this project and the others in the shop, move up to start then when you save.",
        });
        root.Children.Add(new Label { Content = "Finished on" });
        root.Children.Add(_date);
        root.Children.Add(new Label { Content = "At (time)" });
        root.Children.Add(_time);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        var cancel = new Button { Content = "Use planned finish", IsCancel = true };
        var ok = new Button { Content = "OK", IsDefault = true };
        ok.SetResourceReference(StyleProperty, "AccentButton");
        ok.Click += (_, _) =>
        {
            if (_date.SelectedDate is not DateTime d) { MessageBox.Show("Pick the date it finished.", Title); return; }
            if (!DateTime.TryParse(_time.Text, out var t)) { MessageBox.Show("Enter a time like 10:30 AM.", Title); return; }
            Finished = d.Date + t.TimeOfDay;
            DialogResult = true;
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        root.Children.Add(buttons);
        Content = root;
    }

    /// <summary>Asks for the finish time of a task that was just marked done (once). Cancel keeps its planned finish.</summary>
    public static void AskIfNeeded(Window? owner, ProjectTaskViewModel t)
    {
        bool finished = t.PercentComplete >= 100 || t.Status == "Done";
        if (!finished || t.IsPhase) { if (!finished) t.ActualFinish = null; return; }
        if (t.ActualFinish != null) return;
        var now = DateTime.Now;
        var suggest = now < t.EndMoment ? now : t.EndMoment;
        if (suggest.TimeOfDay > ShopCalendar.CloseOn(suggest)) suggest = suggest.Date + ShopCalendar.CloseOn(suggest);
        suggest = suggest.Date.AddMinutes(Math.Round(suggest.TimeOfDay.TotalMinutes / 15.0) * 15);
        var w = new FinishTimeWindow(t.Name, suggest) { Owner = owner };
        t.ActualFinish = w.ShowDialog() == true ? w.Finished : t.EndMoment;
    }
}
