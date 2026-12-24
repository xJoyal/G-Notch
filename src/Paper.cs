using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

// A picture behind the open notch, in every style: your own, your wallpaper, or the cover of the song. It is darkened, so the white text on it stays readable.
partial class Notch
{
    public static readonly string[] Papers = { "", "file", "wallpaper", "cover" }, PaperNames = { "Off", "Your own picture", "Your wallpaper", "The song's cover" };
    public static string PaperFile { get { return Path.Combine(Settings.DataDir, "notch-picture.jpg"); } }
    public static string Paper { get { string p = Settings.Get("notch.paper", ""); return Array.IndexOf(Papers, p) > 0 ? p : ""; } }
    readonly Border paper = new Border { Opacity = 0, IsHitTestVisible = false }; readonly Border paperShade = new Border { IsHitTestVisible = false }; string papered; readonly ScaleTransform paperZoom = new ScaleTransform(1, 1, .5, .5);
    bool Papered { get { return paper.Background != null; } }

    // your picture, no larger than the notch can show it. Throws when it is no picture
    public static void Take(string file, string to)
    {
        BitmapSource b; using (var f = File.OpenRead(file)) b = BitmapFrame.Create(f, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); double k = Math.Min(1, 1400.0 / Math.Max(1, Math.Min(b.PixelWidth, b.PixelHeight * 3))); if (k < 1) b = new TransformedBitmap(b, new ScaleTransform(k, k));
        var j = new JpegBitmapEncoder { QualityLevel = 88 }; j.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(to)) j.Save(f);
    }
    // as the notch opens: the right picture, a little too large, that settles into place
    void PutPaper()
    {
        string p = Paper, file = p == "file" ? PaperFile : p == "wallpaper" ? Wallpaper.Current() : null; ImageSource pic = null; string key = p;
        try { if (p == "cover") { pic = Media.Art; key += Media.Title + Media.Artist; } else if (file != null && File.Exists(file)) { key += file + File.GetLastWriteTimeUtc(file).Ticks; if (key != papered) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.DecodePixelWidth = 1100; b.UriSource = new Uri(file); b.EndInit(); b.Freeze(); pic = b; } } else key = ""; }
        catch (Exception e) { App.Log("notch picture: " + e.Message); key = ""; }   // gone or no picture: the plain surface stays
        if (key == papered && p != "cover") { if (Papered) Settle(); return; } papered = key; paper.Background = pic == null ? null : new ImageBrush(pic) { Stretch = Stretch.UniformToFill, RelativeTransform = paperZoom }; if (Papered) Settle();
        paperShade.Background = new LinearGradientBrush(Color.FromArgb(118, 6, 7, 12), Color.FromArgb(176, 6, 7, 12), 90); paper.Child = paperShade;
    }
    void Settle() { if (!Motions.Full) return; var a = new DoubleAnimation(1.16, 1, TimeSpan.FromMilliseconds(900)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; paperZoom.BeginAnimation(ScaleTransform.ScaleXProperty, a); paperZoom.BeginAnimation(ScaleTransform.ScaleYProperty, a); }

    // the bar for volume and brightness, whole or in steps
    void Steps() { bool on = Settings.Bool("osd.steps", false); osdBar.Width = on ? 164 : 90; osdBar.Height = osdFill.Height = on ? 7 : 4; osdBar.OpacityMask = !on ? null : new DrawingBrush(new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(0, 0, 4.6, 7), 1.5, 1.5))) { TileMode = TileMode.Tile, Viewbox = new Rect(0, 0, 6.3, 7), ViewboxUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 6.3, 7), ViewportUnits = BrushMappingMode.Absolute }; }
}
