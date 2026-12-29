using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MettleShopManager.Views;

public record HubItem(string Title, string Description, ICommand Command, bool AdminOnly = false, string? Page = null);

/// <summary>A "+ New ..." button at the top of a section page.</summary>
public record HubAction(string Label, ICommand Command, bool Accent = false, bool AdminOnly = false, string? Page = null);

/// <summary>A section's landing page: one tile per page in that section.</summary>
public class CategoryHubView : UserControl
{
    public CategoryHubView(string section, string title, string blurb, IEnumerable<HubItem> items, bool isAdmin, UIElement? below = null, IEnumerable<HubAction>? actions = null)
    {
        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
        root.Children.Add(new TextBlock { Text = section.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Res("MutedBrush") });
        root.Children.Add(new TextBlock { Text = title, FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Res("DarkBrush") });
        root.Children.Add(new TextBlock { Text = blurb, Foreground = Res("MutedBrush"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 16) });

        if (actions != null)
        {
            var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
            foreach (var a in actions)
            {
                if (a.AdminOnly && !isAdmin) continue;
                if (a.Page != null && !MettleShopManager.Services.PageAccess.CanOpen(a.Page)) continue;
                var b = new Button { Content = a.Label, Command = a.Command, Margin = new Thickness(0, 0, 8, 8) };
                if (a.Accent) b.SetResourceReference(StyleProperty, "AccentButton");
                bar.Children.Add(b);
            }
            if (bar.Children.Count > 0) root.Children.Add(bar);
        }

        var wrap = new WrapPanel();
        foreach (var it in items)
        {
            if (it.AdminOnly && !isAdmin) continue;
            if (it.Page != null && !MettleShopManager.Services.PageAccess.CanOpen(it.Page)) continue;   // the role can't open it
            var body = new StackPanel();
            body.Children.Add(new TextBlock { Text = it.Title, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Res("DarkBrush") });
            body.Children.Add(new TextBlock { Text = it.Description, FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = Res("MutedBrush"), Margin = new Thickness(0, 4, 0, 0) });
            var tile = new Button
            {
                Content = body, Command = it.Command, Width = 250, MinHeight = 96, Margin = new Thickness(0, 0, 14, 14),
                Padding = new Thickness(16, 12, 16, 12), HorizontalContentAlignment = HorizontalAlignment.Left,
                VerticalContentAlignment = VerticalAlignment.Top, Cursor = Cursors.Hand,
                Background = Res("SurfaceBrush"), BorderBrush = Res("LineBrush"), BorderThickness = new Thickness(1),
                Foreground = Res("DarkBrush"), ToolTip = "Open " + it.Title,
            };
            tile.Template = TileTemplate();
            wrap.Children.Add(tile);
        }
        root.Children.Add(wrap);
        if (below != null) root.Children.Add(below);
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
    }

    private Brush Res(string key) => TryFindResource(key) as Brush ?? Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;

    private static ControlTemplate TileTemplate()
    {
        var t = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border)) { Name = "B" };
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        border.AppendChild(cp);
        t.VisualTree = border;
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(0xFF, 0x59, 0x10)), "B"));
        hover.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "B"));
        t.Triggers.Add(hover);
        return t;
    }
}
