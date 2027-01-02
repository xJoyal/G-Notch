using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The notch and dock of a limited-time theme: pictures made in 3D beforehand, in data\themes\<id>. The frame is cut in nine and
// stretches with the notch; what hangs from it swings on a spring, reels turn. Nothing is calculated in 3D here.
class Costume
{
    public string Id, Name; public bool PaleShut, PaleOpen, SlotPale; public double Slot = 1.5;
    public class Part { public BitmapSource[] Cut; public double[] In, X, Y; public double Tile; }   // the nine pieces; In: how far it reaches over the notch; X, Y: its four lines; Tile: the edges repeat whole blocks this big instead of stretching (0: they stretch)
    public class Loose { public BitmapSource Pic; public int Side; public double X, Y, Px, Py, W, H; public bool Turns; }
    public Part Open, Card, Shut, Tray; public BitmapSource SlotPic; public readonly List<Loose> Loose_ = new List<Loose>();
    internal const double K = .8;   // made for a screen 1920 wide at 125%
    internal static string Dir { get { return Path.Combine(Settings.DataDir, "themes"); } }

    static Costume now; static string asked = ""; static readonly object gate = new object(); internal static string Asked { get { return asked; } }   // the cursor asks from another thread, and may ask while it is still being read
    // the theme that is on, or null
    public static Costume Now { get { string id = Settings.Get("notch.theme", ""); lock (gate) { if (id == asked) return now; asked = id; now = null; if (id.Length > 0) try { now = Load(Path.Combine(Dir, id)); } catch (Exception e) { App.Log("theme " + id + ": " + e.Message); } return now; } } }

    internal static void Forget() { lock (gate) { asked = ""; now = null; } }   // its files came back: read them again
    internal static Costume Load(string dir)
    {
        string id = Path.GetFileName(dir); if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[a-z0-9-]{1,40}$")) throw new InvalidDataException("not a theme's name");
        var v = File.ReadAllLines(Path.Combine(dir, "skin.txt")).Where(l => l.IndexOf('=') > 0).ToDictionary(l => l.Substring(0, l.IndexOf('=')), l => l.Substring(l.IndexOf('=') + 1)); Func<string, double[]> n = k => v[k].Split(',').Select(q => double.Parse(q, CultureInfo.InvariantCulture)).ToArray();
        var s = new Costume { Id = id, Name = v["name"], PaleShut = n("pale")[0] > 0, PaleOpen = n("pale")[1] > 0, Slot = n("slot")[0], Open = Nine(Pic(dir, "open"), n("open")), Card = Nine(Pic(dir, "card"), n("open")), Shut = Nine(Pic(dir, "shut"), n("shut")), Tray = Nine(Pic(dir, "tray"), n("tray")), SlotPic = Pic(dir, "slot") }; var mid = new byte[4]; new FormatConvertedBitmap(s.SlotPic, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(s.SlotPic.PixelWidth / 2, s.SlotPic.PixelHeight / 2, 1, 1), mid, 4, 0); s.SlotPale = mid[0] + mid[1] + mid[2] > 420 && mid[3] > 128;
        foreach (string k in v.Keys.Where(k => k.StartsWith("hang") || k.StartsWith("spin"))) { var a = n(k); s.Loose_.Add(new Loose { Pic = Pic(dir, k), Turns = k.StartsWith("spin"), Side = (int)a[0], X = a[1] * K, Y = a[2] * K, Px = a[3] * K, Py = a[4] * K, W = a[5] * K, H = a[6] * K }); }
        if (v.ContainsKey("tile")) s.Open.Tile = s.Card.Tile = s.Shut.Tile = Math.Max(8, n("tile")[0]);
        return s;
    }
    static BitmapSource Pic(string dir, string name) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(Path.Combine(dir, name + ".png")); b.EndInit(); b.Freeze(); return b; }
    static Part Nine(BitmapSource b, double[] into)
    {
        double w = b.PixelWidth / 1.5, h = b.PixelHeight / 1.5; var p = new Part { In = into.Select(q => q * K).ToArray(), X = new[] { 0, into[0], w - into[2], w }, Y = new[] { 0, into[1], h - into[3], h }, Cut = new BitmapSource[9] };
        for (int i = 0; i < 9; i++) { int x0 = (int)Math.Round(p.X[i % 3] * 1.5), x1 = Math.Min(b.PixelWidth, (int)Math.Round(p.X[i % 3 + 1] * 1.5)), y0 = (int)Math.Round(p.Y[i / 3] * 1.5), y1 = Math.Min(b.PixelHeight, (int)Math.Round(p.Y[i / 3 + 1] * 1.5)); var c = new CroppedBitmap(b, new Int32Rect(x0, y0, Math.Max(1, x1 - x0), Math.Max(1, y1 - y0))); var own = new WriteableBitmap(c); own.Freeze(); p.Cut[i] = own; }
        return p;
    }
    // the frame round a notch at r
    internal static void Draw(DrawingContext c, Part p, Rect r)
    {
        double[] x = { r.X - p.In[0], r.X, r.Right, r.Right + p.In[2] }, y = { r.Y - p.In[1], r.Y, r.Bottom, r.Bottom + p.In[3] };
        for (int i = 0; i < 9; i++) { int a = i % 3, b = i / 3; if (x[a + 1] > x[a] && y[b + 1] > y[b]) { var to = new Rect(x[a], y[b], x[a + 1] - x[a], y[b + 1] - y[b]); if (p.Tile > 0 && a + b == 1 | a + b == 3) c.DrawRectangle(Blocks(p, i, a == 1, to), null, to); else c.DrawImage(p.Cut[i], to); } }
    }
    // how big one block is so that the blocks end at the far edge as they do in the picture: a whole number of them, and what was left over there
    internal static double Block(double piece, double tile, double length) { double rest = piece / tile % 1; if (rest > .98 || rest < .02) rest = 0; double n = Math.Max(rest > 0 ? 0 : 1, Math.Round(length / (tile * K) - rest)) + rest; return length / n; }
    static Brush Blocks(Part p, int i, bool flat, Rect to)
    {
        double piece = flat ? p.X[2] - p.X[1] : p.Y[2] - p.Y[1], one = Block(piece, p.Tile, flat ? to.Width : to.Height), whole = Math.Max(1, Math.Floor(piece / p.Tile + .02)), part = Math.Min(1, whole * p.Tile / piece);
        var q = new ImageBrush(p.Cut[i]) { TileMode = TileMode.Tile, Stretch = Stretch.Fill, ViewportUnits = BrushMappingMode.Absolute, Viewbox = flat ? new Rect(0, 0, part, 1) : new Rect(0, 0, 1, part), Viewport = flat ? new Rect(to.X, to.Y, one * whole, to.Height) : new Rect(to.X, to.Y, to.Width, one * whole) }; q.Freeze(); return q;
    }
}

partial class NotchShape
{
    double swing, vSwing, turned, vTurn;
    static double Wide(double h) { return Math.Max(0, Math.Min(1, (h - 46) / 44)); }   // 0 closed, 1 open
    // how far down the notch moves so that the frame's upper edge has room
    internal double Lift { get { return Around.Top; } }
    // how far a theme's frame reaches over the notch now
    internal Thickness Around { get { var s = look == "theme" ? Costume.Now : null; if (s == null) return new Thickness(0); double k = Wide(h); Func<int, double> f = i => s.Shut.In[i] * (1 - k) + s.Open.In[i] * k; return new Thickness(f(0), f(1), f(2), f(3)); } }
    void Swung(double dw, double dh) { vSwing += Math.Max(-1.6, Math.Min(1.6, dh * .03 + dw * .012)); vTurn += Math.Max(-9, Math.Min(9, dh * .22 + dw * .05)); }
    bool Swinging(double dt)
    {
        if (level > lastLevel) vSwing += (seed % 2 == 0 ? 1 : -1) * level * dt * 2.4; Pull(ref swing, ref vSwing, 0, 42, 2.1, dt); swing = Math.Max(-.6, Math.Min(.6, swing)); vTurn += (level * 2.2 - vTurn) * Math.Min(1, dt * 1.8); turned = (turned + vTurn * dt) % (2 * Math.PI);
        return Math.Abs(swing) > .004 || Math.Abs(vSwing) > .03 || Math.Abs(vTurn) > .04;
    }
    internal static void TestTheme(Action<string, bool> check, string temp)
    {
        string dir = Path.Combine(Costume.Dir, "theme-try"); Directory.CreateDirectory(dir);
        try
        {
            foreach (string n in "open card shut tray slot hang0 spin0".Split(' ')) { var b = new WriteableBitmap(n == "open" ? 950 : 300, n == "open" ? 560 : 300, 96, 96, PixelFormats.Bgra32, null); using (var f = File.Create(Path.Combine(dir, n + ".png"))) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); e.Save(f); } }
            File.WriteAllText(Path.Combine(dir, "skin.txt"), "name=Try\npale=0,1\nslot=1.5\nopen=50,40,50,30\nshut=30,5,30,5\ntray=20,20,20,20\nhang0=-1,5,5,20,0,40,80\nspin0=1,5,5,50,50,100,100\n");
            var s = Costume.Load(dir); check("theme: its parts are read", s.Name == "Try" && s.PaleOpen && !s.PaleShut && s.Loose_.Count == 2 && s.Loose_[1].Turns && s.Open.Cut.Length == 9 && Math.Abs(s.Open.In[0] - 40) < .01);
            check("theme: blocks stay whole at every width", Enumerable.Range(40, 600).All(w => { double one = Costume.Block(528, 48, w), n = w / one; return Math.Abs(n - Math.Round(n)) < 1e-6 && one > 24 && one < 80; }) && Math.Abs(200 / Costume.Block(187.2, 48, 200) % 1 - .9) < 1e-6);
            bool no = false; try { Costume.Load(Path.Combine(dir, "..", "Try me")); } catch (InvalidDataException) { no = true; } check("theme: a wrong name is refused", no);
            { var f = new NotchShape(); f.Look("theme", Brushes.Black, false, false); bool own = f.IsHitTestVisible; f.Fit(230, 34); f.Level = 1; bool shut = f.Move(.04); f.Fit(470, 160); f.Level = 0; f.Level = 1; check("theme: music moves it only while it is open", !shut && f.Move(.04)); f.Look("ice", Brushes.Black, false, false); check("theme: only a theme's frame takes the cursor", own && !f.IsHitTestVisible && f.Around.Top == 0); }
            string worn = Settings.Get("notch.theme", ""); Settings.Hold("notch.theme", "theme-try"); Costume first = null, second = null; var other = new System.Threading.Thread(() => first = Costume.Now); other.Start(); while (Costume.Asked != "theme-try") System.Threading.Thread.Sleep(0); second = Costume.Now; other.Join(); Settings.Hold("notch.theme", worn); check("theme: asked for from two sides at once, both get it", first != null && first == second);
            string here = dir, away = here + "-away"; Costume.Forget(); Settings.Hold("notch.theme", "theme-try"); Directory.Move(here, away); bool none = Costume.Now == null; Directory.Move(away, here); bool still = Costume.Now == null; Costume.Forget(); bool back = Costume.Now != null; Settings.Hold("notch.theme", worn); Costume.Forget(); check("theme: its files were gone and came back, it is worn again", none && still && back);
            string tray = Path.Combine(here, "tray.png"); bool whole = Drops.Whole(here); File.Move(tray, tray + ".off"); bool less = Drops.Whole(here); File.WriteAllText(tray, ""); less |= Drops.Whole(here); File.Delete(tray); File.Move(tray + ".off", tray); check("theme: one picture missing or empty, and it counts as broken", whole && !less && Drops.Whole(here));
            var clock = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 120; i++) { var v = new DrawingVisual(); using (var c = v.RenderOpen()) Costume.Draw(c, s.Open, new Rect(100, 0, 400 + i, 100 + i)); } double ms = clock.Elapsed.TotalMilliseconds / 120; check("theme: the frame is drawn quickly (" + ms.ToString("0.00") + " ms)", ms < 2);
            var q = new NotchShape(); q.Swung(400, 150); double most = 0; int steps = 0; while (q.Swinging(.033) && steps < 2000) { steps++; most = Math.Max(most, Math.Abs(q.swing)); } check("theme: what hangs swings when it opens and comes to rest (" + steps + ")", most > .08 && steps > 20 && steps < 300);
        }
        finally { Directory.Delete(dir, true); }
    }
    void Themed(DrawingContext c)
    {
        var s = Costume.Now; if (s == null) return; double k = Wide(h); var r = new Rect(M, 0, w, h);
        if (k < 1) { c.PushOpacity(1 - k); Costume.Draw(c, s.Shut, r); c.Pop(); } if (k <= 0) return;
        if (k < 1) c.PushOpacity(k); Costume.Draw(c, h > 170 ? s.Open : s.Card, r);
        foreach (var o in s.Loose_)
        {
            double x = (o.Side < 0 ? M : o.Side > 0 ? M + w : M + w / 2) + o.X, y = h + o.Y; c.PushTransform(new RotateTransform((o.Turns ? turned * (o.Side < 0 ? 1 : -1) : -swing * (1 + .25 * o.Side)) * 180 / Math.PI, x, y)); c.DrawImage(o.Pic, new Rect(x - o.Px, y - o.Py, o.W, o.H)); c.Pop();
        }
        if (k < 1) c.Pop();
    }
}
