using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Two more cards: a glass of water that fills as you drink, and a photo of your own. And the cards on Horizon's front page, if you like them there.
partial class Notch
{
    static bool Decked { get { return Is("cards") || Is("horizon") && Settings.Bool("horizon.cards", false); } }
    readonly WaterCard kWater = new WaterCard(); readonly Border kPhoto = new Border(); readonly StackPanel kNoPhoto = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; string photoHad = "";
    static string PhotoFile { get { return Path.Combine(Settings.DataDir, "card-photo.jpg"); } }
    void BuildCards3()
    {
        Card_("water", kWater, new Thickness(0), () => { Today.Water++; kWater.Splash(); }); var g = new Grid(); kNoPhoto.Children.Add(UI.Glyph("\uE8B9", 20, dim)); var t = Say_("Choose a photo", 12, false); t.Margin = new Thickness(0, 7, 0, 0); kNoPhoto.Children.Add(t); g.Children.Add(kNoPhoto); g.Children.Add(kPhoto); Card_("photo", g, new Thickness(0), PickPhoto);
    }
    void PaintCards3()
    {
        kWater.Go(); string now = File.Exists(PhotoFile) ? File.GetLastWriteTimeUtc(PhotoFile).Ticks.ToString() : ""; if (now == photoHad) return; photoHad = now; kPhoto.Background = null; if (now == "") return;
        try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.DecodePixelHeight = 420; b.UriSource = new Uri(PhotoFile); b.EndInit(); b.Freeze(); kPhoto.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; } catch (Exception e) { App.Log("photo card: " + e.Message); }
    }
    void PickPhoto()
    {
        var t = new System.Threading.Thread(() =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Choose a photo for the card", Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.tif;*.tiff" }; if (d.ShowDialog() != true) return; string file = d.FileName;
            App.UI.BeginInvoke(new Action(() => { try { Take(file, PhotoFile); Open(); if (Decked) Choose(Tab.Home); PaintCards3(); } catch (Exception e) { App.Log("photo card: " + e.Message); Osd.Show("\uE783", "That picture can't be read", -1); } }));
        });
        t.SetApartmentState(System.Threading.ApartmentState.STA); t.IsBackground = true; t.Start();
    }
}

// How much you drank today: the card is the glass, and its water moves.
class WaterCard : FrameworkElement
{
    double t, at, v, wild = .2, asked = -9; int have; readonly DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
    public WaterCard() { tick.Tick += (s, e) => { if (!IsVisible) { tick.Stop(); return; } Step(.033); InvalidateVisual(); }; }
    internal static double Full(int glasses, double goal) { return Math.Max(0, Math.Min(1, glasses / Math.Max(1, goal))); }
    void Step(double dt) { t += dt; if (t - asked > 1) { asked = t; have = Today.Water; } double to = Full(have, Settings.WaterGoal); v += ((to - at) * 40 - v * 5) * dt; at += v * dt; wild += (.2 - wild) * dt * 1.4; }
    public void Go() { have = Today.Water; if (Motions.Any) tick.Start(); else { at = Full(have, Settings.WaterGoal); InvalidateVisual(); } } public void Splash() { have = Today.Water; wild = 1.6; if (!Motions.Any) Go(); }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 20) return; double top = h - 6 - (h - 46) * Math.Max(0, at); int n = have; double goal = Settings.WaterGoal; g.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x10, 0x1A, 0x2C), Color.FromRgb(0x0B, 0x12, 0x20), 90), null, new Rect(0, 0, w, h));
        for (int layer = 0; layer < 2; layer++) { var s = new StreamGeometry(); double a = (layer == 0 ? 3.6 : 3) * (.6 + wild), f = layer == 0 ? .045 : .06, go = t * (layer == 0 ? 1.7 : -2.3); using (var o = s.Open()) { o.BeginFigure(new Point(0, h), true, true); for (double x = 0; x <= w + 5; x += 5) o.LineTo(new Point(x, top + (layer == 0 ? -3 : 0) + a * Math.Sin(x * f + go)), true, true); o.LineTo(new Point(w + 5, h), true, true); } s.Freeze(); g.DrawGeometry(layer == 0 ? UI.B(0x663FA9FF) : (Brush)new LinearGradientBrush(Color.FromRgb(0x4F, 0xC3, 0xFF), Color.FromRgb(0x1C, 0x5F, 0xD0), 90), null, s); }
        if (at > .04) for (int i = 0; i < 7; i++) { double u = (t * (.16 + i * .02) + i * .37) % 1, y = h - u * (h - top), x = w * (.12 + .13 * i) + 3 * Math.Sin(t * 2 + i); g.DrawEllipse(null, new Pen(UI.B(0x80FFFFFF), 1), new Point(x, y), 1.5 + i % 3, 1.5 + i % 3); }
        Func<string, double, bool, FormattedText> say = (q, size, bold) => new FormattedText(q, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, Brushes.White, 1);
        g.DrawText(say(n + " / " + goal.ToString("0"), 18, true), new Point(14, 10)); g.DrawText(say(n >= goal ? "Well done" : "A click adds a glass", 11, false), new Point(14, 34));
    }
}
