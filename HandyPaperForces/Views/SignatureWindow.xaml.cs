using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace HandyPaperForces.Views;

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

        var width = (int)Canvas.ActualWidth;
        var height = (int)Canvas.ActualHeight;
        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(Canvas);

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
