using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// Your words over the whole screen as a board of lamps, still when they fit and running by when they don't. Up and down changes the colour, a click ends it.
class LedBoard : Big
{
    const int Rows = 40; static readonly uint[][] looks = { new[] { 0xFFFF9F2E, 0xFFFF9F2E }, new[] { 0xFFFF3B5C, 0xFFFF7AC6 }, new[] { 0xFF35E0FF, 0xFF5E7BFF }, new[] { 0xFF5BF08A, 0xFFC8FF5B }, new[] { 0xFFFFFFFF, 0xFFDCE8FF } }; readonly byte[] lamps; readonly int wide, cols; readonly double cell; readonly Lamps_ board = new Lamps_(); readonly SpringRun run; double at; int look;
    public static void Start(string words) { App.Open(new LedBoard(words)); }
    public LedBoard(string words) : base("LED board")
    {
        cell = Scr.H / Rows; cols = (int)Math.Ceiling(Scr.W / cell); lamps = Read(words, Rows, out wide); look = (int)Settings.Num("led.look", 0, 0, looks.Length - 1); Room.Background = Brushes.Black; Room.Children.Add(board); Paint(); bool runs = wide > cols - 4; at = runs ? -cols * .35 : (wide - cols) / 2.0; double shown = 0;
        run = new SpringRun(dt => { shown += dt; if (runs) { at += dt * 34; if (at > wide) at = -cols; } board.Show(lamps, wide, Rows, cols, cell, at, Math.Min(1, shown / .7)); return runs || shown < .8; }); Loaded += (s, e) => run.Go(); Closed += (s, e) => run.Stop(); MouseLeftButtonUp += (s, e) => Leave(); KeyDown += (s, e) => { if (e.Key == Key.Up || e.Key == Key.Down) { look = (look + (e.Key == Key.Up ? 1 : looks.Length - 1)) % looks.Length; Settings.Set("led.look", look); Paint(); run.Go(); } else if (e.Key == Key.Space || e.Key == Key.Enter) Leave(); };
    }
    void Paint() { board.Colours(looks[look][0], looks[look][1], cell); }
    // which lamps the words need: rows x wide, 0 to 255
    internal static byte[] Read(string words, int rows, out int wide) { var f = new FormattedText(words.Length == 0 ? " " : words, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), rows * .74, Brushes.White, 1); wide = Math.Max(1, Math.Min(4000, (int)Math.Ceiling(f.WidthIncludingTrailingWhitespace) + 2)); var v = new DrawingVisual(); using (var g = v.RenderOpen()) g.DrawText(f, new Point(1, (rows - f.Height) / 2)); var b = new RenderTargetBitmap(wide, rows, 96, 96, PixelFormats.Pbgra32); b.Render(v); var px = new byte[wide * rows * 4]; b.CopyPixels(px, wide * 4, 0); var o = new byte[wide * rows]; for (int i = 0; i < o.Length; i++) o[i] = px[i * 4 + 3]; return o; }
    // one small picture, a dot for each lamp, laid under a mask of round holes
    class Lamps_ : FrameworkElement
    {
        WriteableBitmap pic; int[] px; Brush holes, glow; uint a, b; public void Colours(uint a, uint b, double cell) { this.a = a; this.b = b; var d = new DrawingGroup(); using (var g = d.Open()) { g.DrawRectangle(Brushes.Black, null, new Rect(0, 0, 10, 10)); } var hole = new GeometryDrawing(Mat.S(Color.FromRgb(4, 4, 6)), null, Geometry.Combine(new RectangleGeometry(new Rect(0, 0, 10, 10)), new EllipseGeometry(new Point(5, 5), 4.1, 4.1), GeometryCombineMode.Exclude, null)); holes = new DrawingBrush(hole) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, cell, cell), ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 10, 10) }; holes.Freeze(); glow = Brushes.Transparent; }
        public void Show(byte[] on, int wide, int rows, int cols, double cell, double at, double open)
        {
            if (pic == null) { pic = new WriteableBitmap(cols, rows, 96, 96, PixelFormats.Bgr32, null); px = new int[cols * rows]; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); } int from = (int)Math.Floor(at); for (int y = 0; y < rows; y++) for (int x = 0; x < cols; x++) { int i = from + x; double v = i >= 0 && i < wide ? on[y * wide + i] / 255.0 : 0; double wake = Math.Max(0, Math.Min(1, open * 2.4 - (double)x / cols - .2)), k = (double)y / rows, lit = .07 + .93 * v * wake; Func<int, int> c = s => (int)(((a >> s & 255) * (1 - k) + (b >> s & 255) * k) * lit); px[y * cols + x] = c(16) << 16 | c(8) << 8 | c(0); } pic.WritePixels(new Int32Rect(0, 0, cols, rows), px, cols * 4, 0); this.cell = cell; InvalidateVisual();
        }
        double cell; protected override void OnRender(DrawingContext g) { if (pic == null) return; var all = new Rect(0, 0, pic.PixelWidth * cell, pic.PixelHeight * cell); g.DrawImage(pic, all); g.DrawRectangle(holes, null, all); }
    }
    public static IEnumerable<Orders.Order> Say(string q) { var m = Regex.Match(q, "^(?:led|banner|big text|sign)\\s+(.{1,200})$", RegexOptions.IgnoreCase); if (m.Success) yield return new Orders.Order { Glyph = "\uE8D2", Text = "LED board: " + m.Groups[1].Value, Kind = "Over the whole screen", Act = () => Start(m.Groups[1].Value) }; }
}

// Three, two, one: large numbers over the screen before a recording, a game or a speech. Clicks go through it.
class CountIn : Window
{
    static CountIn open; readonly SpringRun run; double t; readonly int from; int said = -1; readonly Face face = new Face(); readonly Action then;
    public static void Start(int from, Action then, string last = "Go") { if (open != null) { open.Close(); return; } open = new CountIn(from, then); open.face.Last = last; open.Closed += (s, e) => open = null; open.Show(); }
    CountIn(int from, Action then)
    {
        this.from = from; this.then = then; UI.Overlay(this, true); Title = "Count in"; Width = Height = 460; Left = Scr.Mid - 230; Top = Scr.T + (Scr.H - 460) / 2; IsHitTestVisible = false; Content = face; SourceInitialized += (s, e) => Native.MakeClickThrough(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        run = new SpringRun(dt => { t += Math.Min(.1, dt); int n = At(from, t); face.N = n; face.Part = t - Math.Floor(t); face.InvalidateVisual(); if (n != said && n >= 0) { said = n; if (Settings.Bool("count.beep", true) && !App.Shooting) TypeSound.Note(Beep(n == 0), 1, .22, .5); if (n == 0 && this.then != null) this.then(); } if (t < from + .9) return true; Close(); return false; }); Loaded += (s, e) => run.Go(); Closed += (s, e) => run.Stop();
    }
    internal static int At(int from, double t) { return Math.Max(0, from - (int)Math.Floor(t)); }
    static float[] Beep(bool last) { int n = last ? 17640 : 6600; var b = new float[n]; double hz = last ? 1046.5 : 698.5; for (int i = 0; i < n; i++) { double x = i / 44100.0; b[i] = (float)((Math.Sin(6.2832 * hz * x) + .3 * Math.Sin(12.566 * hz * x)) * .7 * Math.Exp(-x * (last ? 7 : 16)) * Math.Min(1, x * 400) * Math.Min(1, (n - i) / 500.0)); } return b; }
    class Face : FrameworkElement
    {
        public int N; public double Part; public string Last = "Go"; protected override void OnRender(DrawingContext g)
        {
            double inn = Math.Min(1, Part / .42), k = Motions.Full ? 1 + .9 * Math.Pow(1 - inn, 3) - .16 * Math.Sin(inn * 3.14) * (1 - inn) : 1, gone = N == 0 ? Math.Max(0, 1 - Math.Max(0, Part - .35) / .5) : Part > .86 ? 1 - (Part - .86) / .14 : 1, o = Math.Min(1, Part / .12) * gone; var c = new Point(230, 230); var a = Theme.Accent; g.PushOpacity(Math.Max(0, o)); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(0xD8, 10, 12, 18), Color.FromArgb(0x90, 10, 12, 18)), new Pen(Mat.S(Color.FromArgb(0x50, 255, 255, 255)), 1.5), c, 176, 176); g.Pop();
            if (N > 0) { double turn = (1 - Part) * 359.9 * Math.PI / 180; var s = new StreamGeometry(); using (var q = s.Open()) { q.BeginFigure(new Point(230, 54), false, false); q.ArcTo(new Point(230 + 176 * Math.Sin(turn), 230 - 176 * Math.Cos(turn)), new Size(176, 176), 0, turn > Math.PI, SweepDirection.Clockwise, true, true); } g.DrawGeometry(null, new Pen(Mat.S(Color.FromArgb(70, a.R, a.G, a.B)), 20) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, s); g.DrawGeometry(null, new Pen(Mat.S(a), 9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, s); }
            var t = new FormattedText(N > 0 ? N.ToString() : Last, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), N > 0 ? 210 : Last.Length > 2 ? 130 : 150, Brushes.White, 1); g.PushOpacity(Math.Max(0, o)); g.PushTransform(new ScaleTransform(k, k, 230, 230)); g.DrawText(t, new Point(230 - t.Width / 2, 226 - t.Height / 2)); g.Pop(); g.Pop();
        }
    }
    public static IEnumerable<Orders.Order> Say(string q) { var m = Regex.Match(q, "^(?:count ?in|count ?down|3 ?2 ?1)(?: (?:from )?(\\d{1,2}))?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; int n = m.Groups[1].Success ? Math.Max(1, Math.Min(60, int.Parse(m.Groups[1].Value))) : 3; yield return new Orders.Order { Glyph = "\uE916", Text = "Count in from " + n, Kind = "Large numbers over the screen", Act = () => Start(n, null) }; }
}

// Any emoji, raining over the screen for some seconds.
static class EmojiRain
{
    class Bit { public double X, Y, V, P, A, S; } static int on, latest;   // a new one may begin while the last still falls: that one gets no more
    public static void Start(int code)
    {
        if (on > 2 || App.Shooting || !Motions.Any) return; Flurry f; try { f = new Flurry(Scr.Px); f.Show(); } catch (Exception e) { App.Log("emoji rain: " + e.Message); return; } on++; int mine = ++latest; var r = new Random(); double k = Scr.K, was = 0; var all = new List<Bit>(); var made = new Dictionary<int, Flurry.Sprite>(); var pic = Emoji.Look.Of(code); var clock = System.Diagnostics.Stopwatch.StartNew(); var t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        t.Tick += (s, e) =>
        {
            double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.05, now - was); was = now; if (now < 6 && mine == latest && all.Count < 70 && r.NextDouble() < dt * 15) { double z = r.NextDouble(); all.Add(new Bit { X = r.NextDouble() * Scr.W, Y = -40, S = 20 + 30 * z, V = 150 + 230 * z, P = r.NextDouble() * 6, A = r.NextDouble() * 360 }); } f.Seen = 1; f.Begin(); foreach (var b in all) { b.Y += b.V * dt; b.A += 40 * Math.Sin(b.P) * dt; double x = b.X + 22 * Math.Sin(now * 1.6 + b.P); int turn = (int)Math.Round(16 * Math.Sin(now * 1.9 + b.P) / 4) + 4, size = (int)(b.S / 5) * 5, key = size * 16 + turn; Flurry.Sprite p; if (!made.TryGetValue(key, out p)) made[key] = p = Flurry.Make(size * .75, k, g => { if (pic == null) return; g.PushTransform(new RotateTransform((turn - 4) * 4)); g.DrawImage(new DrawingImage(pic), new Rect(-size / 2.0, -size / 2.0, size, size)); g.Pop(); }); f.Put(p, x * k, b.Y * k, 1); } f.End(); all.RemoveAll(b => b.Y > Scr.H + 50); if (now > 6 && all.Count == 0) { t.Stop(); f.Dispose(); on--; }
        }; t.Start();
    }
    static readonly Dictionary<string, int> known = new Dictionary<string, int> { { "heart", 0x2764 }, { "hearts", 0x2764 }, { "fire", 0x1F525 }, { "party", 0x1F389 }, { "star", 0x2B50 }, { "stars", 0x2B50 }, { "money", 0x1F4B8 }, { "laugh", 0x1F602 }, { "cry", 0x1F62D }, { "love", 0x1F60D }, { "cool", 0x1F60E }, { "clap", 0x1F44F }, { "dog", 0x1F436 }, { "pizza", 0x1F355 }, { "rocket", 0x1F680 }, { "skull", 0x1F480 }, { "cake", 0x1F382 }, { "flower", 0x1F338 }, { "ghost", 0x1F47B } };
    internal static int Code(string s) { int c; if (known.TryGetValue(s.ToLowerInvariant(), out c)) return c; if (s.Length == 0) return 0; c = char.IsHighSurrogate(s[0]) && s.Length > 1 ? char.ConvertToUtf32(s[0], s[1]) : s[0]; return c > 0x2100 && Emoji.Look.Knows(c) ? c : 0; }
    public static IEnumerable<Orders.Order> Say(string q) { var m = Regex.Match(q, "^(?:rain|make it rain) (\\S+)$", RegexOptions.IgnoreCase); int c = m.Success ? Code(m.Groups[1].Value) : 0; if (c != 0) yield return new Orders.Order { Emoji = c, Text = "Let it rain", Kind = "Over the whole screen, for some seconds", Act = () => Start(c) }; }
}
