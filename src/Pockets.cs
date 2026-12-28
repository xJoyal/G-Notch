using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

// Drag files over the notch and it opens into pockets: keep them, make them smaller, one PDF, one zip, copy. A sheet of paper hangs over
// the pocket you are at, its lid lifts, and when you let go the sheet drops in and the work begins. The files themselves stay as they are.
class Pockets : FrameworkElement
{
    public class Pocket { public string Glyph, Name, Says; public Action<string[]> Do; internal double Up, V; }
    const double W = 84, H = 58, Gap = 8, Side = 16; public const double Tall = 104; List<Pocket> all = new List<Pocket>(); string[] files = new string[0]; int at = -1; double px, pv, fall = -1, came; bool over; readonly SpringRun run; Action after;
    public Pockets() { IsHitTestVisible = false; Height = Tall; VerticalAlignment = VerticalAlignment.Top; HorizontalAlignment = HorizontalAlignment.Center; run = new SpringRun(Step); }
    public double Wide { get { return 2 * Side + all.Count * W + (all.Count - 1) * Gap; } } public bool Falling { get { return fall >= 0; } }

    internal static List<Pocket> For(string[] f)
    {
        var l = new List<Pocket> { new Pocket { Glyph = "\uE7B8", Name = "Keep", Says = "On the shelf, to drag out later", Do = Shelf.Add } }; var pics = f.Where(ShelfWork.IsPicture).ToArray(); var films = f.Where(ShelfWork.IsVideo).ToArray(); var both = pics.Concat(films).ToArray();
        if (both.Length > 0) l.Add(new Pocket { Glyph = "\uE73F", Name = "Smaller", Says = films.Length > 0 ? "A lighter copy, easier to send" : "A lighter picture, easier to send", Do = q => ShelfWork.Do("Making it smaller", () => Each(both, p => ShelfWork.IsVideo(p) ? ShelfWork.Video(p) : ShelfWork.Picture(p, "jpg", 1920, 80))) });
        if (pics.Length > 0) l.Add(new Pocket { Glyph = "\uEA90", Name = "PDF", Says = pics.Length == 1 ? "This picture as a PDF" : pics.Length + " pictures in one PDF", Do = q => ShelfWork.Do("Making a PDF", () => FileTools.Pdf(pics)) });
        if (films.Length == 1 && f.Length == 1) l.Add(new Pocket { Glyph = "\uE8C6", Name = "Trim", Says = "Keep the best part of it", Do = q => App.Open(new TrimPanel(films[0])) });
        l.Add(new Pocket { Glyph = "\uE8B7", Name = "Zip", Says = f.Length == 1 ? "Packed into a zip" : f.Length + " files in one zip", Do = q => ShelfWork.Do("Zipping", () => ShelfWork.Zip(q)) });
        if (PhoneOut.Can(f)) l.Add(new Pocket { Glyph = "\uE8EA", Name = "Phone", Says = "To your phone, over your own Wi-Fi", Do = PhoneOut.Give });
        l.Add(new Pocket { Glyph = "\uE8C8", Name = "Copy", Says = "Then paste it anywhere", Do = q => { var c = new System.Collections.Specialized.StringCollection(); c.AddRange(q); try { Clipboard.SetFileDropList(c); Osd.Show("\uE8C8", q.Length == 1 ? "Copied" : q.Length + " files copied", -1); } catch (Exception) { Osd.Show("\uE783", "The clipboard is busy", -1); } } }); return l;
    }
    // one after the other; the last one is what Do puts on the shelf and speaks of
    static string Each(string[] f, Func<string, string> work) { string last = null; foreach (var p in f) { if (last != null) { string had = last; App.UI.BeginInvoke(new Action(() => Shelf.Put(had))); } last = work(p); } return last; }

    public void Show(string[] f) { files = f; all = For(f); Width = Wide; at = -1; fall = -1; over = true; came = 0; px = Wide / 2; pv = 0; run.Go(); }
    internal void Pretend(string[] f, int i) { Show(f); at = i; px = Mid(i); came = 1; all[i].Up = 1; InvalidateVisual(); }   // for the pictures
    public void Hide() { if (Falling) return; over = false; at = -1; run.Go(); }
    internal static int Which(double x, int n) { double p = x - Side + Gap / 2; int i = (int)Math.Floor(p / (W + Gap)); return Math.Max(0, Math.Min(n - 1, i)); }
    public void Over(double x) { if (Falling) return; at = Which(x, all.Count); run.Go(); }
    // the sheet drops in; then done, then the work
    public void Drop(double x, Action done) { if (all.Count == 0) { done(); return; } at = Which(x, all.Count); var p = all[at]; var f = files; Action go = () => { over = false; done(); p.Do(f); }; if (!Motions.Full) { go(); return; } after = go; fall = 0; run.Go(); }
    static double Mid(int i) { return Side + i * (W + Gap) + W / 2; }
    internal bool Step(double dt)
    {
        dt = Math.Min(.05, dt); InvalidateVisual(); bool go = false; came += (over ? 1 : -1) * dt / .45; came = Math.Max(0, Math.Min(1, came)); go |= over ? came < 1 : came > 0; for (int i = 0; i < all.Count; i++) { var p = all[i]; double to = i == at ? 1 : 0; Notch.Step(ref p.Up, ref p.V, to, dt, 260, 15); go |= Math.Abs(p.Up - to) + Math.Abs(p.V) * .02 > .004; }
        if (at >= 0) { Notch.Step(ref px, ref pv, Mid(at), dt, 190, 17); go |= Math.Abs(px - Mid(at)) + Math.Abs(pv) * .05 > .2; } if (fall >= 0) { fall += dt / .32; go = true; if (fall >= 1) { fall = -1; at = -1; var a = after; after = null; if (a != null) Dispatcher.BeginInvoke(a); } } return go;
    }
    static FormattedText T(string s, double size, Brush b, FontFamily f, FontWeight w) { return new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(f, FontStyles.Normal, w, FontStretches.Normal), size, b, 1.25); }
    internal SolidColorBrush Ink = UI.White as SolidColorBrush;   // the surface's text colour
    protected override void OnRender(DrawingContext g)
    {
        var acc = Theme.Accent; var k_ = Ink.Color; for (int i = 0; i < all.Count; i++)
        {
            var p = all[i]; double u = Math.Max(0, Math.Min(1.15, p.Up)), late = Math.Max(0, Math.Min(1, came * 1.7 - i * .14)), pop = DotCard.Pop(late), x = Side + i * (W + Gap), y = 14 + 3 * (1 - u); if (pop <= .02) continue; var r = new Rect(x, y, W, H); g.PushTransform(new ScaleTransform(pop * (1 + .05 * u), pop * (1 + .05 * u), x + W / 2, y + H / 2));
            if (u > .05) for (int k = 4; k > 0; k--) { var halo = r; halo.Inflate(k * 1.8, k * 1.8); g.DrawRoundedRectangle(Mat.S(Color.FromArgb((byte)(16 * u), acc.R, acc.G, acc.B)), null, halo, 17 + k * 1.8, 17 + k * 1.8); }
            g.DrawRoundedRectangle(new LinearGradientBrush(Mat.Mix(Color.FromArgb(44, k_.R, k_.G, k_.B), Color.FromArgb(120, acc.R, acc.G, acc.B), Math.Min(1, u)), Mat.Mix(Color.FromArgb(20, k_.R, k_.G, k_.B), Color.FromArgb(48, acc.R, acc.G, acc.B), Math.Min(1, u)), 90), new Pen(new LinearGradientBrush(Color.FromArgb((byte)(90 + 90 * Math.Min(1, u)), 255, 255, 255), Color.FromArgb(24, 255, 255, 255), 90), 1), r, 16, 16);
            // the slot the sheet goes into: a dark mouth that opens
            double mouth = 26 + 22 * Math.Min(1, u), open = 1.6 + 4.4 * u; g.DrawRoundedRectangle(UI.B(0xB0000000), new Pen(Mat.S(Color.FromArgb((byte)(60 + 150 * Math.Min(1, u)), 255, 255, 255)), .8), new Rect(x + W / 2 - mouth / 2, y + 8 - open / 2, mouth, open), open / 2, open / 2);
            var ic = T(p.Glyph, 16, Ink, UI.Icons, FontWeights.Normal); g.DrawText(ic, new Point(x + W / 2 - ic.Width / 2, y + 17 + u)); var n = T(p.Name, 11.5, Ink, UI.Font, FontWeights.SemiBold); g.DrawText(n, new Point(x + W / 2 - n.Width / 2, y + H - 19)); g.Pop();
        }
        if (at >= 0 || Falling) { var says = T(at >= 0 && at < all.Count ? all[at].Says : "", 11, Mat.S(Color.FromArgb(170, Ink.Color.R, Ink.Color.G, Ink.Color.B)), UI.Font, FontWeights.Normal); if (says.Width > 0) { g.PushOpacity(came); g.DrawText(says, new Point(Math.Max(Side, Math.Min(Wide - Side - says.Width, px - says.Width / 2)), 80)); g.Pop(); } }
        if (at < 0) return; double f = Math.Max(0, fall), down = f * f * 30, tilt = Math.Max(-16, Math.Min(16, pv * .05)) * (1 - f); g.PushClip(new RectangleGeometry(new Rect(-20, -40, Wide + 40, 40 + 22 - 3))); g.PushTransform(new TranslateTransform(px, -1 + down)); g.PushTransform(new RotateTransform(tilt, 0, 14)); int many = Math.Min(3, files.Length); g.PushOpacity(came);
        for (int i = many - 1; i >= 0; i--) { g.PushTransform(new RotateTransform(i * 7 * (1 - f), 0, 18)); var page = new StreamGeometry(); using (var o = page.Open()) { o.BeginFigure(new Point(-9, 0), true, true); o.PolyLineTo(new[] { new Point(4, 0), new Point(9, 5), new Point(9, 22), new Point(-9, 22) }, true, true); } g.DrawGeometry(Mat.S(i == 0 ? Colors.White : Color.FromRgb(0xC9, 0xD2, 0xE0)), new Pen(UI.B(0x40000000), .6), page); if (i == 0) { g.DrawLine(new Pen(Mat.S(acc), 1.6), new Point(-5, 7), new Point(1, 7)); for (int k = 0; k < 2; k++) g.DrawLine(new Pen(UI.B(0x50303848), 1.2), new Point(-5, 11.5 + 4 * k), new Point(5, 11.5 + 4 * k)); } g.Pop(); }
        g.Pop(); g.Pop(); g.Pop(); g.Pop();
    }
}

partial class Notch
{
    readonly Pockets pockets = new Pockets(); int dragSeen; DateTime dropped;
    void Pick(DragEventArgs e) { dragSeen++; if (dragOver) return; pockets.Show((string[])e.Data.GetData(DataFormats.FileDrop) ?? new string[0]); dragOver = true; Layout(); Fade(pockets, true); }
    // Windows says leave and enter again at every part of the notch the cursor crosses: gone is only who does not come back at once
    void Leave() { int seen = dragSeen; var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) }; wait.Tick += (s, e) => { wait.Stop(); if (seen != dragSeen || pockets.Falling || !dragOver) return; pockets.Hide(); dragOver = false; Layout(); Fade(pockets, false); }; wait.Start(); }
    void Fall(DragEventArgs e) { dragSeen++; dropped = DateTime.Now.AddSeconds(3); e.Handled = true; pockets.Drop(e.GetPosition(pockets).X, () => { dragOver = false; Layout(); Fade(pockets, false); }); }
}
