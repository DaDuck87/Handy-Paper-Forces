using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MettleShopManager.Views;

public partial class SignatureWindow : Window
{
    public byte[]? SignatureImage { get; private set; }
    public string SignedByName { get; private set; } = "";

    public SignatureWindow(string defaultSignedBy)
    {
        InitializeComponent();
        SignedByBox.Text = defaultSignedBy;
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        Canvas.Strokes.Clear();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (Canvas.Strokes.Count == 0)
        {
            MessageBox.Show("Please sign before saving.", "No signature", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var width = Math.Max(1, (int)Canvas.ActualWidth);
        var height = Math.Max(1, (int)Canvas.ActualHeight);
        // Draw through a brush: RenderTargetBitmap.Render(Canvas) would include the canvas's
        // position in the window and cut off part of the signature. White background and dark
        // ink so it prints the same in light and dark theme.
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            foreach (var stroke in Canvas.Strokes)
            {
                var copy = stroke.Clone();
                copy.DrawingAttributes.Color = Colors.Black;
                copy.Draw(dc);
            }
        }
        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        SignatureImage = ms.ToArray();
        SignedByName = SignedByBox.Text.Trim();

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
