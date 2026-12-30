using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Your favourite apps and tools in a wheel around the cursor. Point at a piece and click, or press its number; what more it can do opens in an arc outside it.
static class Ring
{
    public class Act { public string Glyph, Name; public Action Do; }
    public class Set_ { public string Id, Glyph, Name; public Act[] Acts; }
    static Act A(string glyph, string name, Action a) { return new Act { Glyph = glyph, Name = name, Do = a }; }
    // to the window you were in, never to whatever is in front by now
    static Act W(string glyph, string name, Action<IntPtr> a) { return A(glyph, name, () => { if (DockBar.OpenWindows().ContainsKey(was)) a(was); else Osd.Show("\uE783", "No window here", -1); }); }
    static void Half(IntPtr w, double x) { if (Native.IsZoomed(w)) Native.Restore(w); Tiler.Fly(w, Tiler.Place(new Rect(x, 0, .5, 1), App.Free)); Native.Front(w); }
    // pieces that are only a door to their arc
    public static readonly Set_[] Sets = {
        new Set_ { Id = "set:music", Glyph = "\uE8D6", Name = "Music", Acts = new[] { A("\uE892", "Previous", () => Media.Previous()), A("\uE768", "Play or pause", () => Media.PlayPause()), A("\uE893", "Next", () => Media.Next()), A("\uE74F", "Mute", () => Audio.Muted = !Audio.Muted) } },
        new Set_ { Id = "set:window", Glyph = "\uE737", Name = "Window", Acts = new[] { W("\uE76B", "Left half", w => Half(w, 0)), W("\uE76C", "Right half", w => Half(w, .5)), W("\uE922", "Maximize", Native.Maximize), W("\uE921", "Minimize", Native.Minimize), W("\uE8BB", "Close", DockBar.CloseWindow) } },
        new Set_ { Id = "set:pc", Glyph = "\uE7F8", Name = "This PC", Acts = new[] { A("\uE722", "Screenshot", () => AppId.Launch("ms-screenclip:")), A("\uE708", "Dark mode", () => DarkMode.On = !DarkMode.On), A("\uE7F4", "Desktop", WinTools.Desktop), A("\uE72E", "Lock", SessionCmd.Lock) } } };

    public const int Most = 10; const string First = "set:music|panel:search|set:window|panel:clipboard|panel:emoji|set:pc|panel:tools|panel:shelf";
    public static List<string> Items { get { return Settings.Get("ring.items", First).Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Where(Known).Take(Most).ToList(); } set { Settings.Set("ring.items", string.Join("|", value.Distinct())); } }
    static MyKeys.Panel Panel_(string i) { return MyKeys.Panels.FirstOrDefault(p => "panel:" + p.Id == i); }
    public static Set_ SetOf(string i) { return Sets.FirstOrDefault(s => s.Id == i); }
    static bool Known(string i) { return SetOf(i) != null || (i.StartsWith("panel:") ? i != "panel:ring" && Panel_(i) != null : i.StartsWith("app:") && AppId.Exists(i.Substring(4))); }
    public static string Name(string i) { var s = SetOf(i); var p = Panel_(i); return s != null ? s.Name : p != null ? p.Name : DockBar.NameOf(i.Substring(4)); }
    public static string Glyph(string i) { var s = SetOf(i); var p = Panel_(i); return s != null ? s.Glyph : p != null ? p.Glyph : null; }   // null: an app, which has a picture
    public static ImageSource Icon(string i, double size) { return ShellIcon.Get(i.Substring(4), (int)(size * 1.6 * Scr.K)); }
    public static UIElement Look(string i, double size) { string y = Glyph(i); if (y != null) { var g = UI.Glyph(y, size * .72, UI.White); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; return g; } var img = new Image { Width = size, Height = size, Source = Icon(i, size) }; RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); return img; }
    public static void Go(string i) { var p = Panel_(i); if (p != null) p.Open(); else if (SetOf(i) == null) DockBar.Go(i.Substring(4)); }
    // what the arc of a piece holds. An app's last files are read apart and come a moment later
    public static void Arc(string i, Action<List<Act>> show)
    {
        var s = SetOf(i); if (s != null) { show(s.Acts.ToList()); return; } if (!i.StartsWith("app:")) { show(new List<Act>()); return; }
        string exe = i.Substring(4), name = Name(i); var l = new List<Act> { A("\uE8A7", "New window", () => AppId.Launch(exe)) }; show(l);
        JumpList.Prepare(exe, null, () => DockBar.OpenWindows().Where(p => string.Equals(p.Value, exe, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).FirstOrDefault());
        JumpList.Get(exe, docs => { if (docs.Count > 0) show(l.Concat(docs.Take(4).Select(d => A(d.Folder ? "\uE8B7" : "\uE8A5", JumpList.Label(d.Path), () => JumpList.Open(exe, name, d.Path)))).ToList()); });
    }

    // ---- how it opens: Ctrl+Alt+R, and a shake of the mouse. Both only once it is turned on ----
    public static bool On { get { return Settings.Bool("ring.on", false); } }
    public static int Style { get { return (int)Settings.Num("ring.look", 0, 0, 2); } }
    static volatile bool shaky; public static bool Shaky { get { return shaky; } } static readonly Shake.Hand hand = new Shake.Hand();
    public static void Start() { Sync(); Settings.Changed += Sync; }
    static void Sync() { shaky = On && Settings.Bool("ring.shake", false); }
    // on the hook's thread, for every move and click: numbers only
    public static void Mouse(int msg, int x, int y, uint time) { if (!shaky) return; if (msg != 0x200) { hand.Rest(); return; } if (hand.Move(x, y, (int)time)) Shaken(); }
    static void Shaken() { App.UI.BeginInvoke(new Action(() => { if (open == null && System.Windows.Forms.Control.MouseButtons == System.Windows.Forms.MouseButtons.None && !Corners.Busy()) Toggle(); })); }   // apart from Mouse, so a plain move makes no garbage

    static RingWindow open; static IntPtr was;
    public static void Toggle() { if (open != null) { open.Leave(); return; } was = Native.GetForegroundWindow(); open = new RingWindow(); var me = open; me.Closed += (s, e) => { if (open == me) open = null; }; me.Show(); }

    // the piece at a direction: 0 is up, clockwise; -1 in the middle
    internal static int At(double x, double y, int n, double hole) { if (n == 0 || x * x + y * y < hole * hole) return -1; double a = Math.Atan2(x, -y) / (2 * Math.PI) * n; return ((int)Math.Round(a) % n + n) % n; }
    // the piece of an arc of m around piece i of n, each wide degrees; -1 beside it
    internal static int ArcAt(double x, double y, int i, int n, int m, double wide) { if (n == 0) return -1; double d = ((Math.Atan2(x, -y) * 180 / Math.PI - 360.0 * i / n) % 360 + 540) % 360 - 180, k = Math.Floor(d / wide + m / 2.0); return k < 0 || k >= m ? -1 : (int)k; }
}

// The wheel itself, drawn. The window around the cursor and the settings page both show this one.
class RingFace : FrameworkElement
{
    public const double S = 560, Hole = 60, Rim = 184, From = 194, Far = 262, Step_ = 25; const double M = S / 2;
    class Piece { public string Id, Name, Glyph; public ImageSource Icon; public Color Tone; public double Out, Vo, Lit, Vl; }
    class Sub { public Ring.Act Act; public double Out, Vo, Lit, Vl; }
    static readonly Color[] Tones = new[] { 0xF5B731, 0x35C8DC, 0x9A7BFF, 0x7ED957, 0x2FC79A, 0xFF8A3D, 0xFF5D5D, 0x5B8CFF, 0xF06BC0, 0xC7D34A }.Select(App.Color_).ToArray();
    readonly List<Piece> pieces; List<Sub> subs = new List<Sub>(); readonly SpringRun run; readonly DispatcherTimer rest = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(130) };
    int over = -1, arc = -1, sub = -1; double t, plate, vp; bool leaving; public int Style = Ring.Style; public Action<Action> Picked; public Action Hub, Gone;
    public bool Empty { get { return pieces.Count == 0; } }

    public RingFace()
    {
        Width = Height = S; int k = 0; pieces = Ring.Items.Select(i => new Piece { Id = i, Name = Ring.Name(i), Glyph = Ring.Glyph(i), Icon = Ring.Glyph(i) == null ? Ring.Icon(i, 30) : null, Tone = Tones[k++ % Tones.Length] }).ToList(); RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        run = new SpringRun(Step); Loaded += (s, e) => run.Go(); Unloaded += (s, e) => { run.Stop(); rest.Stop(); }; rest.Tick += (s, e) => { rest.Stop(); OpenArc(over); }; Say();
        MouseMove += (s, e) => Point_(e.GetPosition(this)); MouseLeave += (s, e) => { if (!leaving) To(-1, -1); };
        MouseLeftButtonUp += (s, e) => { var p = e.GetPosition(this); double r = Math.Sqrt((p.X - M) * (p.X - M) + (p.Y - M) * (p.Y - M)); e.Handled = true; if (r < Hole) { if (Hub != null) Hub(); } else if (over < 0) { if (Picked != null) Picked(null); } else Pick(); };
    }
    protected override HitTestResult HitTestCore(PointHitTestParameters p) { return new PointHitTestResult(this, p.HitPoint); }
    public void Still() { t = 9; plate = 1; foreach (var p in pieces) p.Out = 1; }

    // ---- where you point ----
    void Point_(Point p)
    {
        double x = p.X - M, y = p.Y - M, r = Math.Sqrt(x * x + y * y); if (arc >= 0 && r > Rim + 2) { int j = Ring.ArcAt(x, y, arc, pieces.Count, subs.Count, Step_); if (r < Far + 14 && j >= 0) { To(arc, j); return; } }
        To(r > Far + 14 ? -1 : Ring.At(x, y, pieces.Count, Hole), -1);
    }
    void To(int i, int j) { if (leaving || i == over && j == sub) return; bool other = i != over; over = i; sub = j; Say(); Cursor = i >= 0 ? Cursors.Hand : null; if (other) { rest.Stop(); if (i >= 0 && i != arc) rest.Start(); } run.Go(); }
    void OpenArc(int i) { if (i < 0 || leaving) return; subs = new List<Sub>(); arc = i; sub = -1; string id = pieces[i].Id; Ring.Arc(id, l => { if (arc != i || leaving) return; subs = l.Select((a, n) => new Sub { Act = a, Out = n < subs.Count ? subs[n].Out : 0 }).ToList(); if (sub >= subs.Count) sub = -1; Say(); run.Go(); }); }
    void Pick()
    {
        if (leaving || over < 0) return; if (sub >= 0 && sub < subs.Count) { var a = subs[sub].Act.Do; if (Picked != null) Picked(a); return; }
        string id = pieces[over].Id; if (Ring.SetOf(id) != null) { rest.Stop(); OpenArc(over); return; } if (Picked != null) Picked(() => Ring.Go(id));
    }
    public void Press(Key k)
    {
        int n = pieces.Count, q = k >= Key.D1 && k <= Key.D9 ? k - Key.D1 : k == Key.D0 ? 9 : k >= Key.NumPad1 && k <= Key.NumPad9 ? k - Key.NumPad1 : -1; if (n == 0) return; if (q >= 0) { if (q < n) { To(q, -1); Pick(); } return; }
        int d = k == Key.Right ? 1 : k == Key.Left ? -1 : 0; if (d != 0) { if (sub >= 0) To(over, Math.Max(0, Math.Min(subs.Count - 1, sub + d))); else To((over < 0 ? d > 0 ? 0 : n - 1 : over + d + n) % n, -1); return; }
        if (k == Key.Up && over >= 0 && sub < 0) { rest.Stop(); if (arc != over) OpenArc(over); if (subs.Count > 0) To(over, 0); } else if (k == Key.Down) To(over, -1); else if (k == Key.Enter || k == Key.Space) Pick();
    }
    string Words { get { return Empty ? "Click to fill the wheel" : over < 0 ? "" : sub >= 0 && sub < subs.Count ? subs[sub].Act.Name : pieces[over].Name; } }
    void Say() { AutomationProperties.SetName(this, Words.Length == 0 ? "Ring" : Words); }
    internal void Try(int i, int j) { Still(); To(i, -1); rest.Stop(); OpenArc(i); foreach (var s in subs) s.Out = 1; j = Math.Min(j, subs.Count - 1); To(i, j); pieces[i].Lit = 1; if (j >= 0) subs[j].Lit = 1; InvalidateVisual(); }

    // the three looks side by side, for the pictures of the app
    internal static Window Film()
    {
        var w = new WrapPanel { Width = 1680 }; var pins = DockBar.Pins().Concat(new[] { @"C:\Windows\explorer.exe", @"C:\Windows\System32\notepad.exe", @"C:\Windows\System32\mspaint.exe" }).Where(AppId.Exists).Take(3).Select(a => "app:" + a).ToList(); Settings.Hold("ring.items", string.Join("|", new[] { "set:music" }.Concat(pins).Concat(new[] { "set:window", "panel:search", "panel:emoji", "set:pc", "panel:clipboard" })));
        for (int i = 0; i < 6; i++) { var f = new RingFace { Style = i % 3 }; if (i == 4) f.Still(); else f.Try(i < 3 ? 0 : i == 3 ? pins.Count + 1 : 2, i < 3 ? i : 0); w.Children.Add(f); } return new Window { Content = w };
    }

    // ---- movement ----
    public void Leave() { if (leaving) return; leaving = true; rest.Stop(); t = 0; if (!Motions.Any) { if (Gone != null) Gone(); return; } run.Go(); }
    static bool Spring(ref double x, ref double v, double to, double stiff, double brake, double dt) { v += ((to - x) * stiff - v * Motions.Brake(stiff, brake)) * dt; x += v * dt; return Math.Abs(to - x) + Math.Abs(v) > .006; }
    bool Step(double dt)
    {
        t += dt; double to = leaving ? 0 : 1; bool more = Spring(ref plate, ref vp, to, 260, leaving ? 32 : 19, dt);
        for (int i = 0; i < pieces.Count; i++) { var p = pieces[i]; double wait = leaving ? 0 : .02 + i * .022; if (t < wait) { more = true; continue; } more |= Spring(ref p.Out, ref p.Vo, to, 230, leaving ? 30 : 17, dt); more |= Spring(ref p.Lit, ref p.Vl, !leaving && (i == over || i == arc && over == i) ? 1 : 0, 420, 26, dt); }
        bool keep = !leaving && arc >= 0 && over == arc; for (int j = 0; j < subs.Count; j++) { var s = subs[j]; more |= Spring(ref s.Out, ref s.Vo, keep ? 1 : 0, 300, keep ? 20 : 34, dt); more |= Spring(ref s.Lit, ref s.Vl, keep && j == sub ? 1 : 0, 420, 26, dt); }
        if (!keep && arc >= 0 && subs.All(s => s.Out < .02)) { arc = sub = -1; subs = new List<Sub>(); } InvalidateVisual();
        if (leaving && (plate < .06 || t > .5)) { if (Gone != null) Dispatcher.BeginInvoke(Gone); return false; } return more;
    }

    // ---- drawing ----
    static Brush B(Color c, double a) { var b = new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B)); b.Freeze(); return b; }
    static Point On_(double deg, double r) { double a = deg * Math.PI / 180; return new Point(M + Math.Sin(a) * r, M - Math.Cos(a) * r); }
    // a piece from angle a1 to a2; its sides run level with each other, so the gap is as wide outside as inside
    static Geometry Wedge(double a1, double a2, double r1, double r2, double gap)
    {
        double g1 = gap / 2 / r1 * 180 / Math.PI, g2 = gap / 2 / r2 * 180 / Math.PI; bool big = a2 - a1 > 180, full = a2 - a1 > 359; if (full) return new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(new Point(M, M), r2, r2), new EllipseGeometry(new Point(M, M), r1, r1));
        var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(On_(a1 + g1, r1), true, true); c.LineTo(On_(a1 + g2, r2), true, true); c.ArcTo(On_(a2 - g2, r2), new Size(r2, r2), 0, big, SweepDirection.Clockwise, true, true); c.LineTo(On_(a2 - g1, r1), true, true); c.ArcTo(On_(a1 + g1, r1), new Size(r1, r1), 0, big, SweepDirection.Counterclockwise, true, true); } g.Freeze(); return g;
    }
    static Geometry Rim_(double a1, double a2, double r) { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(On_(a1, r), false, false); c.ArcTo(On_(Math.Min(a2, a1 + 359.9), r), new Size(r, r), 0, a2 - a1 > 180, SweepDirection.Clockwise, true, true); } g.Freeze(); return g; }
    static readonly Typeface face = new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), icons = new Typeface(UI.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), ink = new Typeface(new FontFamily("Segoe Print, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static FormattedText T(string s, Typeface f, double size, Brush b, double wide, int lines) { var t = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, f, size, b, 1.25) { TextAlignment = TextAlignment.Center, MaxTextWidth = wide, MaxLineCount = lines, Trimming = TextTrimming.CharacterEllipsis }; return t; }
    static void Put(DrawingContext d, FormattedText t, Point at) { d.DrawText(t, new Point(at.X - t.MaxTextWidth / 2, at.Y - t.Height / 2)); }
    static readonly DrawingBrush[] dots = new DrawingBrush[Tones.Length];
    static Brush Dots(int i) { if (dots[i] == null) { dots[i] = new DrawingBrush(new GeometryDrawing(B(Tones[i], 1), null, new EllipseGeometry(new Point(3, 3), 1.5, 1.5))) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 6, 6), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 6, 6), ViewboxUnits = BrushMappingMode.Absolute }; dots[i].Freeze(); } return dots[i]; }

    protected override void OnRender(DrawingContext d)
    {
        bool paper = Style == 1, led = Style == 2; Color ground = App.Color_(paper ? 0xFBF7EC : led ? 0x08080A : 0x1D1D22), text = App.Color_(paper ? 0x2A2622 : 0xF4F4F6); var font = paper ? ink : face; double show = Math.Max(0, Math.Min(1, plate * 1.4)); int n = pieces.Count; var mid = new Point(M, M); if (show <= 0) return;
        d.PushOpacity(show); d.PushTransform(new ScaleTransform(.3 + .7 * plate, .3 + .7 * plate, M, M));
        d.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0x70, 0, 0, 0), .86), new GradientStop(Color.FromArgb(0, 0, 0, 0), 1) }), null, new Point(M, M + 5), Rim + 26, Rim + 26);
        d.DrawEllipse(B(ground, paper ? 1 : led ? .98 : .96), paper ? new Pen(B(text, .9), 1.6) : new Pen(B(Colors.White, led ? .1 : .16), 1), mid, Rim + 5, Rim + 5);
        double each = n == 0 ? 360 : 360.0 / n; for (int i = 0; i < n; i++)
        {
            var p = pieces[i]; double o = Math.Max(0, p.Out), lit = Math.Max(0, Math.Min(1.1, p.Lit)), a = each * i + (1 - o) * (Motions.Full ? -70 : 0), push = 7 * lit; if (o < .02) continue; d.PushOpacity(Math.Min(1, o * 1.3)); var dir = On_(a, 1); d.PushTransform(new TranslateTransform((dir.X - M) * push, (dir.Y - M) * push));
            var g = Wedge(a - each / 2, a + each / 2, Hole + 5, Hole + 5 + (Rim - Hole - 5) * Math.Min(1.04, o), n == 1 ? 0 : 3);
            if (lit > .02 && !paper) d.DrawGeometry(null, new Pen(B(p.Tone, .22 * lit), 9), g);
            d.DrawGeometry(paper ? B(ground, 1) : led ? B(App.Color_(0x121215), 1) : (Brush)new RadialGradientBrush(Color.FromArgb(0x16, 255, 255, 255), Color.FromArgb(0x30, 255, 255, 255)) { MappingMode = BrushMappingMode.Absolute, Center = mid, GradientOrigin = mid, RadiusX = Rim, RadiusY = Rim }, paper ? new Pen(B(text, .85), 1.5) : null, g);
            if (lit > .02) { d.PushOpacity(Math.Min(1, lit)); if (led) d.DrawGeometry(Dots(i % Tones.Length), null, g); else d.DrawGeometry(new RadialGradientBrush(Color.FromArgb((byte)(paper ? 0x90 : 0x38), p.Tone.R, p.Tone.G, p.Tone.B), Color.FromArgb(0xE0, p.Tone.R, p.Tone.G, p.Tone.B)) { MappingMode = BrushMappingMode.Absolute, Center = mid, GradientOrigin = mid, RadiusX = Rim, RadiusY = Rim }, null, g); d.Pop(); }
            if (!paper) d.DrawGeometry(null, new Pen(B(p.Tone, .55 + .45 * lit), 2.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Rim_(a - each / 2 + 1.6, a + each / 2 - 1.6, Hole + 5 + (Rim - Hole - 5) * Math.Min(1.04, o) - 1.5));
            var at = On_(a, 128 * Math.Min(1.05, o)); double z = 1 + .12 * lit; double wide = Math.Min(84, Math.Max(40, 2 * 128 * Math.Sin(Math.Min(90, each / 2) * Math.PI / 180) - 14));
            if (led && lit > .3) d.DrawRoundedRectangle(B(ground, .8), null, new Rect(at.X - wide / 2, at.Y - 30, wide, 58), 14, 14); d.PushTransform(new ScaleTransform(z, z, at.X, at.Y));
            if (p.Glyph != null) Put(d, T(p.Glyph, icons, 23, B(paper ? Dim(p.Tone, .72 - .32 * Math.Min(1, lit)) : Mix(p.Tone, Colors.White, led ? 0 : Math.Min(1, lit)), 1), 60, 1), new Point(at.X, at.Y - 9)); else if (p.Icon != null) d.DrawImage(p.Icon, new Rect(at.X - 15, at.Y - 26, 30, 30));
            Put(d, T(p.Name, font, paper ? 10.5 : 11, B(text, .72 + .28 * Math.Min(1, lit)), wide, 1), new Point(at.X, at.Y + 17)); d.Pop(); d.Pop(); d.Pop();
        }
        if (arc >= 0 && arc < n) for (int j = 0; j < subs.Count; j++)
        {
            var s = subs[j]; double o = Math.Max(0, Math.Min(1.06, s.Out)), lit = Math.Max(0, Math.Min(1.1, s.Lit)); if (o < .02) continue; var tone = pieces[arc].Tone; double a = each * arc + (j - (subs.Count - 1) / 2.0) * Step_ * Math.Min(1.03, .4 + .6 * o), r1 = Rim + 8 + (From - Rim - 8) * o, r2 = r1 + (Far - From) * o; var g = Wedge(a - Step_ / 2, a + Step_ / 2, r1 + 5 * lit, r2 + 5 * lit, 5);
            d.PushOpacity(Math.Min(1, o)); d.DrawGeometry(B(paper || led ? ground : App.Color_(0x2A2A31), paper || led ? 1 : .97), new Pen(paper ? B(text, .85) : B(tone, .35 + .5 * lit), 1.4) { LineJoin = PenLineJoin.Round }, g); if (lit > .02) { d.PushOpacity(Math.Min(1, lit)); d.DrawGeometry(led ? Dots(arc % Tones.Length) : B(tone, paper ? .7 : .8), null, g); d.Pop(); }
            var at = On_(a, (r1 + r2) / 2 + 5 * lit); if (led && lit > .3) { d.PushClip(g); d.DrawRoundedRectangle(B(ground, .8), null, new Rect(at.X - 40, at.Y - 25, 80, 50), 14, 14); d.Pop(); }
            Put(d, T(s.Act.Glyph, icons, 19, B(paper ? Dim(tone, lit > .5 ? .4 : .72) : Mix(tone, Colors.White, led ? 0 : Math.Min(1, lit)), 1), 60, 1), new Point(at.X, at.Y - 9)); Put(d, T(s.Act.Name, font, 10.5, B(text, .8 + .2 * Math.Min(1, lit)), 78, 1), new Point(at.X, at.Y + 14)); d.Pop();
        }
        d.DrawEllipse(B(paper ? ground : App.Color_(0x0B0B0D), 1), new Pen(paper ? B(text, .9) : B(over >= 0 ? pieces[over].Tone : Colors.White, over >= 0 ? .6 : .14), 1.5), mid, Hole - 2, Hole - 2);
        string w = Words; if (w.Length == 0) Put(d, T("\uE713", icons, 18, B(text, .55), 60, 1), mid); else { bool num = over >= 0 && sub < 0 && over < 10; Put(d, T(w, font, 14, B(text, 1), 98, 3), new Point(M, num ? M - 7 : M)); if (num) Put(d, T(((over + 1) % 10).ToString(), face, 11, B(text, .5), 60, 1), new Point(M, M + 27)); }
        d.Pop(); d.Pop();
    }
    static Color Mix(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
    static Color Dim(Color a, double k) { return Mix(Colors.Black, a, k); }
}

class RingWindow : Window
{
    readonly RingFace face = new RingFace(); bool done;
    public RingWindow()
    {
        const double S = RingFace.S, R = RingFace.Far + 8; UI.Overlay(this, false); Title = "Ring"; Width = Height = S; var c = System.Windows.Forms.Control.MousePosition; double k = Scr.K;   // as near to the cursor as the arc has room for
        Left = Math.Max(Scr.L + R, Math.Min(Scr.R - R, c.X / k)) - S / 2; Top = Math.Max(Scr.T + R, Math.Min(Scr.B - R, c.Y / k)) - S / 2; Content = face; if (!Motions.Any) face.Still();
        face.Gone = Close_; face.Hub = () => { Leave(); App.Open(new RingEdit()); }; face.Picked = a => { Leave(); if (a != null) Dispatcher.BeginInvoke(a, DispatcherPriority.Background); };
        MouseRightButtonUp += (s, e) => Leave(); KeyDown += (s, e) => { if (e.Key == Key.Escape) Leave(); else face.Press(e.Key); }; Deactivated += (s, e) => Leave(); Loaded += (s, e) => { if (!App.Shooting) { Activate(); Focus(); } };
    }
    public void Leave() { IsHitTestVisible = false; face.Leave(); }
    void Close_() { if (done) return; done = true; Dispatcher.BeginInvoke(new Action(() => { try { Close(); } catch (InvalidOperationException) { } })); }
    internal void Try(int i, int j) { face.Try(i, j); }
}

class RingEdit : DropPanel
{
    readonly WrapPanel now = new WrapPanel(), more = new WrapPanel();
    public RingEdit() : base(500)
    {
        Title = "The ring"; ConfigWindow.ThinBars(this); Body.Children.Add(Kit.Title("The ring")); var says = UI.Text("In it now, clockwise from the top. Click one to take it out.", 12, UI.Grey, FontWeights.Normal); says.Margin = new Thickness(2, 0, 0, 8); Body.Children.Add(says); Body.Children.Add(now); var add = UI.Text("Click to add. Up to " + Ring.Most + ".", 12, UI.Grey, FontWeights.Normal); add.Margin = new Thickness(2, 12, 0, 8); Body.Children.Add(add); Body.Children.Add(new ScrollViewer { Content = more, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var foot = UI.Text("Ctrl+Alt+R opens it once it is turned on in Settings > Shortcuts. “Ring” in the search bar always does.", 12, UI.Grey, FontWeights.Normal); foot.TextWrapping = TextWrapping.Wrap; foot.Margin = new Thickness(2, 10, 0, 0); Body.Children.Add(foot); Fill();
    }
    static Border Chip(string i, Action a) { var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(9, 6, 12, 6) }; row.Children.Add(new Border { Width = 20, Height = 20, Child = Ring.Look(i, 20) }); var t = UI.Text(Ring.Name(i), 12.5, UI.White, FontWeights.SemiBold); t.Margin = new Thickness(8, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center; t.MaxWidth = 130; t.TextTrimming = TextTrimming.CharacterEllipsis; row.Children.Add(t); var b = UI.Clickable(row, 15, a, null); b.Background = UI.Tile; b.Margin = new Thickness(0, 0, 6, 6); return b; }
    void Fill()
    {
        now.Children.Clear(); more.Children.Clear(); var l = Ring.Items; foreach (var x in l) { string i = x; now.Children.Add(Chip(i, () => { Ring.Items = l.Where(y => y != i).ToList(); Fill(); })); }
        foreach (var x in Ring.Sets.Select(s => s.Id).Concat(DockBar.Pins().Select(a => "app:" + a)).Concat(MyKeys.Panels.Where(p => p.Id != "ring").Select(p => "panel:" + p.Id)).Where(y => !l.Contains(y))) { string i = x; more.Children.Add(Chip(i, () => { if (l.Count >= Ring.Most) { Osd.Show("\uE783", "Up to " + Ring.Most, -1); return; } Ring.Items = l.Concat(new[] { i }).ToList(); Fill(); })); }
    }
}

// Ctrl twice, with nothing between: the light goes down and rings run together where the cursor is.
class FindCursor : Window
{
    static FindCursor open; static int taps; static long at; static bool down;
    // from the keyboard hook, for every key: quick, and only counts. Two short presses of the same Ctrl within half a second
    internal static bool Tap(int vk, bool press, long ms) { bool ctrl = vk == 0xA2 || vk == 0xA3 || vk == 0x11; if (!ctrl) { taps = 0; down = false; return false; } if (press) { if (down) return false; down = true; if (ms - at > 480) taps = 0; at = ms; return false; } bool held = !down || ms - at > 260; down = false; if (held) { taps = 0; return false; } if (++taps < 2) return false; taps = 0; return true; }
    public static void Key(int vk, bool press) { if (Tap(vk, press, Environment.TickCount) && Settings.Bool("cursor.find", true) && Settings.Enabled) App.UI.BeginInvoke(new Action(() => { if (!Native.ForegroundIsFullscreen()) Show_(); })); }
    internal static void Show_() { if (open != null) return; open = new FindCursor(); open.Closed += (s, e) => open = null; open.Show(); }
    readonly SpringRun run; double t; readonly Light light = new Light();
    FindCursor() { UI.Overlay(this, true); Title = "Cursor"; Left = Scr.L; Top = Scr.T; Width = Scr.W; Height = Scr.H; Content = light; IsHitTestVisible = false; SourceInitialized += (s, e) => Native.MakeClickThrough(new System.Windows.Interop.WindowInteropHelper(this).Handle); run = new SpringRun(dt => { t += dt; var p = System.Windows.Forms.Control.MousePosition; light.At = new Point(p.X / Scr.K - Left, p.Y / Scr.K - Top); light.T = t; light.InvalidateVisual(); if (t < 1.35) return true; Dispatcher.BeginInvoke(new Action(Close)); return false; }); Loaded += (s, e) => run.Go(); Closed += (s, e) => run.Stop(); }
    class Light : FrameworkElement
    {
        public Point At; public double T;
        protected override void OnRender(DrawingContext d)
        {
            double k = Math.Min(1, T * 6) * Math.Min(1, Math.Max(0, (1.35 - T) * 4)), e = 1 - Math.Pow(1 - Math.Min(1, T / .75), 3), r = 90 + 700 * (1 - e); var g = new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 0, 0, 0), 0), new GradientStop(Color.FromArgb(0, 0, 0, 0), .62), new GradientStop(Color.FromArgb((byte)(150 * k), 0, 0, 0), 1) }) { MappingMode = BrushMappingMode.Absolute, Center = At, GradientOrigin = At, RadiusX = r, RadiusY = r }; d.DrawRectangle(g, null, new Rect(0, 0, ActualWidth, ActualHeight)); if (!Motions.Any) return;
            for (int i = 0; i < 3; i++) { double p = Math.Max(0, Math.Min(1, (T - i * .13) / .62)); if (p <= 0 || p >= 1) continue; double q = Math.Pow(1 - p, 2.2); d.DrawEllipse(null, new Pen(new SolidColorBrush(i == 1 ? UI.Accent.Color : Colors.White) { Opacity = Math.Min(1, p * 2.4) * .85 }, 2 + q * 5), At, 26 + q * 330, 26 + q * 330); } double hit = Math.Max(0, 1 - Math.Abs(T - .86) * 5); if (hit > 0) d.DrawEllipse(null, new Pen(new SolidColorBrush(Colors.White) { Opacity = hit }, 3), At, 30 + (1 - hit) * 16, 30 + (1 - hit) * 16);
        }
    }
}
