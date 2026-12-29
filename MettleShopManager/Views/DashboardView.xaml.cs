using System.Linq;
using System.Windows.Controls;
using MettleShopManager.ViewModels;

namespace MettleShopManager.Views;

public partial class DashboardView : UserControl
{
    private readonly DashboardViewModel _vm = new();
    public DashboardView()
    {
        InitializeComponent();
        DataContext = _vm;
    }

    /// <summary>Admin: the dashboard banner's wording (blank = built-in wording) or hide it, for everyone.</summary>
    private void Banner_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        using var db = new MettleShopManager.Data.AppDbContext();
        var company = db.Companies.Find(1);
        if (company == null) return;
        var win = new System.Windows.Window
        {
            Title = "Dashboard banner", Width = 520, SizeToContent = System.Windows.SizeToContent.Height,
            WindowStartupLocation = System.Windows.WindowStartupLocation.CenterOwner, Owner = System.Windows.Window.GetWindow(this), ResizeMode = System.Windows.ResizeMode.NoResize,
        };
        win.SetResourceReference(BackgroundProperty, "BgBrush");
        var root = new StackPanel { Margin = new System.Windows.Thickness(20) };
        root.Children.Add(new TextBlock { Text = "Leave a line blank for the built-in wording, or type - to leave it empty.", TextWrapping = System.Windows.TextWrapping.Wrap, Margin = new System.Windows.Thickness(0, 0, 0, 10) });
        TextBox Field(string label, string value, string hint)
        {
            root.Children.Add(new Label { Content = label });
            var tb = new TextBox { Text = value, ToolTip = hint };
            root.Children.Add(tb);
            return tb;
        }
        var lbl = Field("Small label (top)", company.BannerLabel, "Blank = your company name");
        var l1 = Field("Headline, line 1 (white)", company.BannerLine1, "Blank = " + DashboardViewModel.DefaultLine1);
        var l2 = Field("Headline, line 2 (orange)", company.BannerLine2, "Blank = " + DashboardViewModel.DefaultLine2);
        var sub = Field("Subtitle", company.BannerSubtitle, "Blank = " + DashboardViewModel.DefaultSubtitle);
        var hide = new CheckBox { Content = "Hide the banner", IsChecked = company.BannerHidden, Margin = new System.Windows.Thickness(0, 10, 0, 0) };
        root.Children.Add(hide);
        var bar = new WrapPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new System.Windows.Thickness(0, 14, 0, 0) };
        var reset = new Button { Content = "Use built-in wording", Margin = new System.Windows.Thickness(0, 0, 8, 0) };
        reset.Click += (_, _) => { lbl.Text = l1.Text = l2.Text = sub.Text = ""; hide.IsChecked = false; };
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        var save = new Button { Content = "Save", Margin = new System.Windows.Thickness(8, 0, 0, 0) };
        save.SetResourceReference(StyleProperty, "AccentButton");
        save.Click += (_, _) => win.DialogResult = true;
        bar.Children.Add(reset); bar.Children.Add(cancel); bar.Children.Add(save); root.Children.Add(bar);
        win.Content = root;
        if (win.ShowDialog() != true) return;
        company.BannerLabel = lbl.Text.Trim(); company.BannerLine1 = l1.Text.Trim(); company.BannerLine2 = l2.Text.Trim();
        company.BannerSubtitle = sub.Text.Trim(); company.BannerHidden = hide.IsChecked == true;
        db.SaveChanges();
        _vm.RefreshCommand.Execute(null);
    }

    /// <summary>Admin: pick which cards show on the dashboard (for everyone; roles still hide what they can't see).</summary>
    private void Customize_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        using var db = new MettleShopManager.Data.AppDbContext();
        var company = db.Companies.Find(1);
        if (company == null) return;
        var hidden = company.DashboardHidden.Split(',', System.StringSplitOptions.RemoveEmptyEntries | System.StringSplitOptions.TrimEntries).ToHashSet();
        var win = new System.Windows.Window
        {
            Title = "Dashboard cards", Width = 360, SizeToContent = System.Windows.SizeToContent.Height,
            WindowStartupLocation = System.Windows.WindowStartupLocation.CenterOwner, Owner = System.Windows.Window.GetWindow(this), ResizeMode = System.Windows.ResizeMode.NoResize,
        };
        win.SetResourceReference(BackgroundProperty, "BgBrush");
        var root = new StackPanel { Margin = new System.Windows.Thickness(20) };
        root.Children.Add(new TextBlock { Text = "Cards shown on the dashboard. Roles still hide cards for pages they can't open.", TextWrapping = System.Windows.TextWrapping.Wrap, Margin = new System.Windows.Thickness(0, 0, 0, 10) });
        var boxes = new System.Collections.Generic.List<(string Key, CheckBox Box)>();
        foreach (var (key, label) in DashboardViewModel.Cards)
        {
            var cb = new CheckBox { Content = label, IsChecked = !hidden.Contains(key), Margin = new System.Windows.Thickness(0, 3, 0, 3) };
            boxes.Add((key, cb)); root.Children.Add(cb);
        }
        var bar = new WrapPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Right, Margin = new System.Windows.Thickness(0, 12, 0, 0) };
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        var save = new Button { Content = "Save", Margin = new System.Windows.Thickness(8, 0, 0, 0) };
        save.SetResourceReference(StyleProperty, "AccentButton");
        save.Click += (_, _) => win.DialogResult = true;
        bar.Children.Add(cancel); bar.Children.Add(save); root.Children.Add(bar);
        win.Content = root;
        if (win.ShowDialog() != true) return;
        company.DashboardHidden = string.Join(",", boxes.Where(b => b.Box.IsChecked != true).Select(b => b.Key));
        db.SaveChanges();
        _vm.RefreshCommand.Execute(null);
    }

    private void DueSoon_DoubleClick(object sender, System.Windows.RoutedEventArgs e) => _vm.OpenDueSoon();

    private void Overdue_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.OpenOverdueCommand.Execute(null);
    private void Recent_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => _vm.OpenRecent();
}
