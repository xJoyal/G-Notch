using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

// The Christmas tree as a thing with weight. Take it by a branch and it dangles from your hand; throw it and it flies, bounces off the edges, topples over
// and lies there, until it gathers itself and hops back onto its foot. A hard knock sends the star and the balls flying; they come back on their own.
partial class Season
{
    internal static readonly string[] TreeLooks = { "Green", "Snow white", "Blossom", "Midnight", "Gold" }, TreeLights = { "Colourful", "Warm", "Ice", "Red and gold", "Off" };
    internal static int TreeLook { get { return Math.Max(0, Array.IndexOf(TreeLooks, Settings.Get("tree.look", "Green"))); } } internal static int TreeLight { get { return Math.Max(0, Array.IndexOf(TreeLights, Settings.Get("tree.lights", "Colourful"))); } }
    internal const double Smallest = .4, Largest = 1.8; internal static double TreeSize { get { return Settings.Num("tree.size", 1, Smallest, Largest); } }
    internal static void TreeTo(double size) { size = Math.Round(Math.Max(Smallest, Math.Min(Largest, size)), 2); if (size != TreeSize) Settings.Set("tree.size", size); Osd.Show("\uE9CA", "Tree " + Math.Round(size * 100) + "%", (size - Smallest) / (Largest - Smallest)); }
    // on the hook's thread: the wheel over the tree sizes it, a right click opens its menu
    static bool eatenRight; internal static volatile bool TreeHeld;
    static bool TreeMouse(int msg, double px, double py, int wheel, Func<bool> desktop)
    {
        if (msg == 0x205 && eatenRight) { eatenRight = false; App.UI.BeginInvoke(new Action(() => TreeMenu(px, py))); return true; } if (msg != 0x204 && msg != 0x20A) return false; eatenRight = false;
        if (!(msg == 0x20A && TreeHeld) && !grabs.Any(g => g.Tree && g.R.Contains(px, py) && (!g.Bare || desktop()))) return false; if (msg == 0x204) { eatenRight = true; return true; } App.UI.BeginInvoke(new Action(() => TreeTo(TreeSize * Math.Pow(1.07, wheel / 120.0)))); return true;
    }
    static void TreeMenu(double px, double py)
    {
        var m = new PopMenu(px + Scr.L, Math.Max(Scr.T + 60, py + Scr.T - 330)) { Down = true }.Header("Christmas tree").Item("\uE710", "Bigger", () => TreeTo(TreeSize * 1.2)).Item("\uE738", "Smaller", () => TreeTo(TreeSize / 1.2)).Item("\uE777", "Its first size", () => TreeTo(1)).Line();
        m.Item("\uE790", "Next colour: " + TreeLooks[(TreeLook + 1) % 5], () => Settings.Set("tree.look", TreeLooks[(TreeLook + 1) % 5])).Item("\uE781", "Next lights: " + TreeLights[(TreeLight + 1) % 5], () => Settings.Set("tree.lights", TreeLights[(TreeLight + 1) % 5])).Line();
        m.Item("\uE945", "Throw it for me", () => { if (open != null) open.world.Toss(); }); if (Settings.Get("tree.balls", "").Length > 0) m.Item("\uE74D", "Take the balls off", () => Settings.Set("tree.balls", "")); m.Item("\uE711", "Put the tree away", Tree).Show();
    }
    // a throw as pictures, for looking at it without the desktop
    internal static void TreeFilm(string dir)
    {
        Settings.Hold("season.tree", "1"); Settings.Hold("tree.x", "420"); Settings.Hold("tree.balls", "30,-90,0;-40,-120,1;10,-180,2;-10,-60,3;60,-70,4;-70,-50,1"); var far = new Point(-999, -999); int n = 0;
        foreach (var look in TreeLooks) { Settings.Hold("tree.look", look); Settings.Hold("tree.lights", TreeLights[n]); Settings.Hold("tree.size", (.6 + .3 * n).ToString(CultureInfo.InvariantCulture)); Film(dir, "look-" + n++, new[] { 40 }, false, far); }
        Settings.Hold("tree.look", "Green"); Settings.Hold("tree.lights", "Colourful"); Settings.Hold("tree.size", "1"); Film(dir, "throw", new[] { 8, 22, 36, 50, 70, 100, 150, 236, 262, 280, 340, 380 }, true, far);
    }
    static void Film(string dir, string name, int[] at, bool toss, Point far)
    {
        var o = new World(0, 1536, 864, 1, false); o.Tops(Edges(new List<Tuple<IntPtr, Rect>>(), 1536, 864)); for (int i = 0; i < 60; i++) o.Step(.016, far); if (toss) o.Throw(1500, -1150, 6); int s = 0; foreach (int stop in at) { for (; s < stop; s++) o.Step(.016, far); using (var f = new Flurry(new System.Drawing.Rectangle(0, 0, 1536, 864))) { o.Fall(f, 1); var b = System.Windows.Media.Imaging.BitmapSource.Create(1536, 864, 96, 96, PixelFormats.Pbgra32, null, f.Page, 1536 * 4); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); using (var to = System.IO.File.Create(System.IO.Path.Combine(dir, name + "-" + stop + ".png"))) e.Save(to); } }
    }
    internal static void TossTree() { if (open != null) open.world.Toss(); }
    static IEnumerable<Orders.Order> SayTree(string q)
    {
        var m = Regex.Match(q, @"^(?:christmas |xmas )?tree (bigger|larger|smaller|throw|toss|\d{2,3} ?%?|green|white|snow white|pink|blossom|midnight|blue|gold)$|^(?:throw|toss) (?:the )?(?:christmas )?tree$", RegexOptions.IgnoreCase); if (!m.Success) yield break; string w = m.Groups[1].Value.ToLowerInvariant(); double n;
        Func<string, Action, Orders.Order> o = (text, act) => new Orders.Order { Emoji = 0x1F384, Text = text, Kind = "Christmas tree", Act = act }; if (!World.TreeOn) { yield return o("Put up the Christmas tree first", Tree); yield break; }
        if (w.Length == 0 || w == "throw" || w == "toss") yield return o("Throw the tree", () => { if (open != null) open.world.Toss(); }); else if (w == "bigger" || w == "larger") yield return o("A bigger tree", () => TreeTo(TreeSize * 1.25)); else if (w == "smaller") yield return o("A smaller tree", () => TreeTo(TreeSize / 1.25));
        else if (double.TryParse(w.TrimEnd('%', ' '), NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) yield return o("Tree at " + Math.Max(40, Math.Min(180, n)) + "%", () => TreeTo(n / 100)); else { string look = w.Contains("white") ? "Snow white" : w == "pink" || w == "blossom" ? "Blossom" : w == "midnight" || w == "blue" ? "Midnight" : w == "gold" ? "Gold" : "Green"; yield return o(look + " tree", () => Settings.Set("tree.look", look)); }
    }

    internal partial class World
    {
        // tX, tY: where its weight sits, Com above its foot; tA: how far it is turned, in radians. In the tree's own measure it is 312 high, whatever its size
        internal enum TreeIs { Stands, Held, Flies, Lies, Rises } internal TreeIs tree; const double Com = 80, Pull = 1700; internal double tX, tY = double.NaN, tA; double tU, tV, tW, tz = double.NaN, tzv, tzB, tCalm, tSince, tKnock, grabX, grabUp, hu1, hv1, rX, rY, rA, rTo, rTime, squash, squashV; int lookB = -1; internal int Knocks;
        class Fallen { public int B; public double X, Y, U, V, A, W, Home = -1, FX, FY; } readonly List<Fallen> fallen = new List<Fallen>(); internal int Loose { get { return fallen.Count; } } internal double TreeScale { get { return tz; } }
        bool TreeMoves { get { return TreeOn && (pulling || tree != TreeIs.Stands || fallen.Count > 0 || Math.Abs(tz - TreeSize) > .002 || Math.Abs(squash) > .004); } }
        // from the tree's own place (across, up from its foot) to the screen, and back
        Point TreeAt(double lx, double up) { double x = lx * tz * (1 + squash * .5), y = (Com - up) * tz + (tree == TreeIs.Stands ? squash * up * tz : 0), c = Math.Cos(tA), s = Math.Sin(tA); return new Point(tX + x * c - y * s, tY + x * s + y * c); }
        Point TreeIn(Point p) { double x = p.X - tX, y = p.Y - tY, c = Math.Cos(tA), s = Math.Sin(tA); return new Point((x * c + y * s) / tz, Com - (y * c - x * s) / tz); }
        bool OnTree(Point p) { if (double.IsNaN(tY)) return false; var q = TreeIn(p); return Math.Abs(q.X) < TreeHalf(q.Y); }
        static readonly double[][] corners = { new[] { -13.0, 0 }, new[] { 13.0, 0 }, new[] { -112.0, 26 }, new[] { 112.0, 26 }, new[] { -72.0, 128 }, new[] { 72.0, 128 }, new[] { -34.0, 220 }, new[] { 34.0, 220 }, new[] { 0.0, 312 } };

        void TreeStep(double dt)
        {
            if (!TreeOn) { TreeHeld = false; return; } Balls(); if (double.IsNaN(tz)) tz = tzB = TreeSize; if (dt <= 0) dt = .001; double want = TreeSize; if (Math.Abs(tz - want) > .0015 || Math.Abs(tzv) > .01) { Notch.Step(ref tz, ref tzv, want, dt, 190, 17); tz = Math.Max(.2, tz); } else { tz = want; tzv = 0; }
            if (double.IsNaN(tY)) { tX = treeX; tY = h - Com * tz; } tSince += dt; tKnock -= dt; if (Math.Abs(squash) + Math.Abs(squashV) > .002) Notch.Step(ref squash, ref squashV, 0, dt, 260, 11); else squash = squashV = 0;
            if (pulling && !pulled && (hand - pressed).Length > 7) { pulled = true; var q = TreeIn(pressed); grabX = q.X; grabUp = q.Y; tree = TreeIs.Held; tSince = 0; tW = 0; hu1 = hu; hv1 = hv; for (int i = fallen.Count - 1; i >= 0; i--) if (fallen[i].Home >= 0) fallen.RemoveAt(i); Puff(treeX, h - 4, 10, 90); } TreeHeld = pulling && pulled;
            switch (tree)
            {
                case TreeIs.Stands: tX = treeX; tY = h - Com * tz; tA = 0; if (tSince > .7) foreach (var q in fallen) if (q.Home == -1) { q.Home = -.12 * (q.B + 1); q.FX = q.X; q.FY = q.Y; if (q.Home < -.9) q.Home = -.9; if (q.Home == 0) q.Home = .001; } break;
                case TreeIs.Held:
                {
                    double ax = Math.Max(-7000, Math.Min(7000, (hu - hu1) / dt)), ay = Math.Max(-7000, Math.Min(7000, (hv - hv1) / dt)); hu1 = hu; hv1 = hv; int n = Math.Max(1, (int)Math.Ceiling(dt / .004)); double e = dt / n, spin = 90 * tz * 90 * tz;
                    for (int i = 0; i < n; i++) { double c = Math.Cos(tA), s = Math.Sin(tA), lx = -grabX * tz, ly = Math.Max(45, grabUp - Com) * tz, x = lx * c - ly * s, y = lx * s + ly * c, fx = -ax, fy = Pull - ay; tW += (x * fy - y * fx) / (spin + x * x + y * y) * e; tW *= Math.Exp(-e * 2.4); tW = Math.Max(-16, Math.Min(16, tW)); tA += tW * e; }
                    { double c = Math.Cos(tA), s = Math.Sin(tA), x = -grabX * tz, y = (grabUp - Com) * tz; tX = hand.X + x * c - y * s; tY = hand.Y + x * s + y * c; } double low = corners.Max(p => TreeAt(p[0], p[1]).Y) - h; if (low > 0) tY -= low; tU = hu; tV = hv; gust = Math.Max(gust, Math.Min(.5, Math.Sqrt(hu * hu + hv * hv) / 4000)); break;
                }
                case TreeIs.Flies: Fly(dt); break;
                case TreeIs.Lies: if (tSince > 2.2 && tSince < 2.9) { tA += .03 * Math.Sin(tSince * 60) * (tSince - 2.2); gust = Math.Max(gust, .35); } if (tSince >= 2.9) Rise(true); break;
                case TreeIs.Rises: { double u = Math.Min(1, tSince / rTime), s = u * u * (3 - 2 * u), hop = rTime > .4 ? 120 * tz : 0; tX = rX + (treeX - rX) * s; tA = rA + (rTo - rA) * s; tY = rY + (h - Com * tz - rY) * s - hop * 4 * u * (1 - u); if (u >= 1) { tree = TreeIs.Stands; tSince = 0; tA = 0; squash = .001; squashV = hop > 0 ? 3.2 : 1.2; gust = Math.Max(gust, hop > 0 ? .8 : .3); Puff(treeX - 14 * tz, h - 4, hop > 0 ? 16 : 6, 130); Puff(treeX + 14 * tz, h - 4, hop > 0 ? 16 : 6, 130); if (festive && App.UI != null && Settings.Num("tree.x", 150) != Math.Round(treeX)) Settings.Set("tree.x", Math.Round(treeX)); } break; }
            }
            Loose_(dt);
        }
        // it gathers itself: back onto its foot, the short way round
        void Rise(bool hop) { rX = tX; rY = tY; rA = tA; rTo = Math.Round(tA / (2 * Math.PI)) * 2 * Math.PI; treeX = Math.Max(70, Math.Min(w - 70, tX)); rTime = hop ? .66 : .3; tree = TreeIs.Rises; tSince = 0; if (hop) Puff(tX, h - 6, 14, 120); }
        internal void Toss() { if (!TreeOn || pulling || double.IsNaN(tY)) return; tU = (treeX < w / 2 ? 1 : -1) * (520 + 700 * r.NextDouble()); tV = -900 - 420 * r.NextDouble(); tW = (r.NextDouble() - .5) * 11; tree = TreeIs.Flies; tSince = tCalm = 0; tY -= 4; Puff(treeX, h - 4, 14, 130); }
        internal void Throw(double u, double v, double spin) { double fast = Math.Sqrt(u * u + v * v), k = fast > 2800 ? 2800 / fast : 1; tU = u * k; tV = v * k; tW = Math.Max(-13, Math.Min(13, spin)); tree = TreeIs.Flies; tSince = tCalm = 0; }

        // a stiff body in small steps: every corner that touches ground, wall or ceiling pushes back where it touches, so it turns as a real one would
        void Fly(double dt)
        {
            int n = Math.Max(1, (int)Math.Ceiling(dt / .004)); double e = dt / n, spin = 92 * tz * 92 * tz; bool touch = false; for (int i = 0; i < n; i++)
            {
                tV += Pull * e; tX += tU * e; tY += tV * e; tA += tW * e; tW *= Math.Exp(-e * .25); double pushX = 0, pushY = 0; foreach (var p in corners)
                {
                    var at = TreeAt(p[0], p[1]); for (int side = 0; side < 4; side++)
                    {
                        double nx = side == 1 ? 1 : side == 2 ? -1 : 0, ny = side == 0 ? -1 : side == 3 ? 1 : 0, deep = side == 0 ? at.Y - h : side == 1 ? -at.X : side == 2 ? at.X - w : -at.Y; if (deep <= 0) continue; if (side == 0) touch = true; if (nx != 0) { if (Math.Abs(pushX) < deep) pushX = nx * deep; } else if (Math.Abs(pushY) < deep) pushY = ny * deep;
                        double rx = at.X - tX, ry = at.Y - tY, vx = tU - tW * ry, vy = tV + tW * rx, vn = vx * nx + vy * ny; if (vn >= 0) continue; double cn = rx * ny - ry * nx, bounce = vn < -170 ? .36 : 0, j = -(1 + bounce) * vn / (1 + cn * cn / spin); tU += j * nx; tV += j * ny; tW += cn * j / spin; if (-vn > 260) Knock(at, -vn);
                        double qx = -ny, qy = nx, vt = (tU - tW * ry) * qx + (tV + tW * rx) * qy, ct = rx * qy - ry * qx, f = Math.Max(-.55 * j, Math.Min(.55 * j, -vt / (1 + ct * ct / spin))); tU += f * qx; tV += f * qy; tW += ct * f / spin;
                    }
                }
                tX += pushX; tY += pushY; if (touch) tW *= Math.Exp(-e * 1.6);
            }
            tCalm = touch && Math.Abs(tU) + Math.Abs(tV) < 60 && Math.Abs(tW) < .5 ? tCalm + dt : 0; if (tCalm < .22 && tSince < 14) return; bool up = Math.Cos(tA) > .94; tU = tV = tW = 0; if (up) Rise(false); else { tree = TreeIs.Lies; tSince = 0; }
        }
        void Knock(Point at, double speed)
        {
            if (tKnock > 0) return; tKnock = .13; Knocks++; double k = Math.Min(1, speed / 1500); gust = Math.Max(gust, .25 + .75 * k); shake = Math.Min(1, shake + .35 * k); Puff(at.X, at.Y, 5 + (int)(26 * k), 120 + 160 * k); if (k > .3) rings.Add(new Ring { X = at.X, Y = at.Y, Far = 40 + 70 * k });
            for (int i = 0; i < 34 * k && all.Count < 700; i++) { double up = 40 + 230 * r.NextDouble(); var p = TreeAt((r.NextDouble() * 2 - 1) * TreeHalf(up), up); all.Add(new Bit { X = p.X, Y = p.Y, S = 1.4 + 2.4 * r.NextDouble(), U = tU * .3 + (r.NextDouble() - .5) * 160, V = tV * .2 - 60 * r.NextDouble(), Loose = true, Heavy = true }); }
            if (speed < 620) return; Action<int, Point> off = (b, p) => fallen.Add(new Fallen { B = b, X = p.X, Y = p.Y, U = tU * .5 + (r.NextDouble() - .5) * 520, V = Math.Min(0, tV * .3) - 180 - 420 * r.NextDouble(), W = (r.NextDouble() - .5) * 18 }); if (!Off(-1)) off(-1, TreeAt(0, 296)); for (int i = 0; i < balls.Count; i++) if (!Off(i) && r.NextDouble() < .25 + .5 * k) off(i, TreeAt(balls[i][0], -balls[i][1]));
        }
        bool Off(int b) { foreach (var q in fallen) if (q.B == b) return true; return false; }
        // the star (-1) and balls that came off: they roll about, and fly home once the tree stands again
        void Loose_(double dt)
        {
            for (int i = fallen.Count - 1; i >= 0; i--)
            {
                var q = fallen[i]; if (q.B >= balls.Count) { fallen.RemoveAt(i); continue; } double r0 = (q.B < 0 ? 13 : 7) * tz;
                if (q.Home != -1 && tree == TreeIs.Stands) { q.Home += dt / .62; if (q.Home < 0) continue; double u = Math.Min(1, q.Home), s = u * u * (3 - 2 * u); var to = q.B < 0 ? TreeAt(Bend(300), 296) : TreeAt(balls[q.B][0], -balls[q.B][1]); q.X = q.FX + (to.X - q.FX) * s; q.Y = q.FY + (to.Y - q.FY) * s - 70 * Math.Sin(u * Math.PI); q.A *= 1 - Math.Min(1, dt * 7); if (u < 1) continue; rings.Add(new Ring { X = to.X, Y = to.Y, Far = q.B < 0 ? 60 : 26 }); gust = Math.Max(gust, .25); if (q.B < 0) swirl = Math.Max(swirl, 5.4); fallen.RemoveAt(i); continue; }
                q.Home = -1; q.V += Pull * dt; q.X += q.U * dt; q.Y += q.V * dt; q.A += q.W * dt; if (q.X < r0 && q.U < 0 || q.X > w - r0 && q.U > 0) { q.X = Math.Max(r0, Math.Min(w - r0, q.X)); q.U *= -.6; } if (q.Y > h - r0) { q.Y = h - r0; if (q.V > 90) { q.V *= -.45; q.U *= .8; } else { q.V = 0; q.U *= Math.Exp(-dt * 1.8); } q.W = q.U / Math.Max(4, r0); }
            }
        }

        // a click on it hangs a ball; let go in the air, it flies
        bool LetTree()
        {
            if (!pulling) return false; pulling = false; TreeHeld = false; if (pulled) { Throw(hu, hv, tW + hu * .0011); return true; } if (tree != TreeIs.Stands) return true;
            var q = TreeIn(pressed); fallen.Clear(); balls.Add(new[] { q.X, -q.Y, r.Next(5) }); if (balls.Count > 40) balls.RemoveAt(0); Settings.Set("tree.balls", string.Join(";", balls.Select(b => string.Format(CultureInfo.InvariantCulture, "{0:0},{1:0},{2:0}", b[0], b[1], b[2])))); hung = Settings.Get("tree.balls", ""); rings.Add(new Ring { X = pressed.X, Y = pressed.Y, Far = 30 }); gust = 1; swirl = Math.Max(swirl, 0); return true;
        }
        void TreeGrabs(List<Grab> g)
        {
            if (!TreeOn || double.IsNaN(tY)) return; if (tree == TreeIs.Stands) { for (int up = 20; up < 286; up += 26) { double half = TreeHalf(up + 13) * tz; if (half > 0) g.Add(new Grab { R = new Rect(tX - half, h - (up + 26) * tz, 2 * half, 26 * tz), Bare = true, Tree = true }); } return; }
            var all_ = corners.Select(p => TreeAt(p[0], p[1])).ToList(); double l = all_.Min(p => p.X), t0 = all_.Min(p => p.Y); g.Add(new Grab { R = new Rect(l, t0, all_.Max(p => p.X) - l, all_.Max(p => p.Y) - t0), Bare = tree == TreeIs.Lies || tree == TreeIs.Rises, Tree = true });   // in the air it can be caught over a window too
        }

        // ---- how it looks ----
        // dark, two in the shade, two in the light, snow on the tips (two)
        static readonly uint[][] needles = { new uint[] { 0x082C2C, 0x0E4A3C, 0x16624C, 0x1C7450, 0x4EC492, 0xC2DCF4, 0xFFFFFF }, new uint[] { 0x4E6A8A, 0x86A8C6, 0xA8C6DE, 0xCFE2F4, 0xFFFFFF, 0xE8F2FF, 0xFFFFFF }, new uint[] { 0x561C42, 0x94366E, 0xBC568E, 0xDE78AE, 0xFFC4E0, 0xFFE4F0, 0xFFFFFF }, new uint[] { 0x0A1238, 0x152464, 0x22409A, 0x3460C8, 0x86BEFF, 0xC8DEFF, 0xFFFFFF }, new uint[] { 0x452808, 0x845412, 0xAA741C, 0xD89E34, 0xFFE090, 0xFFF2CC, 0xFFFFFF } };
        static Color Needle(int look, int i) { uint c = needles[look][i]; return Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c); }
        static readonly int[][] bulbs = { new[] { 4, 5, 6, 7, 8 }, new[] { 0, 0, 0, 0, 0 }, new[] { 2, 6, 2, 6, 6 }, new[] { 3, 0, 3, 0, 3 } };
        void TreeFresh() { int look = TreeLook; if (look == lookB && (Math.Abs(tzB - tz) < .0015 || TreeMoves)) return; foreach (int key in made.Keys.Where(q => q <= -670000 && q > -674000).ToList()) made.Remove(key); if (!TreeMoves) tzB = tz; lookB = look; }   // painted anew for its size once it has come to rest

        // While it only stands there, it is painted a few times a second on a small canvas of its own and copied from there: a third of the work.
        Flurry canvas; Flurry.Sprite painted; double paintAt, canvasZ; internal void TreeDone() { if (canvas != null) canvas.Dispose(); canvas = null; painted = null; }
        void Tree_(Flurry f, double k)
        {
            if (double.IsNaN(tY)) return; TreeFresh(); bool swirls = tree == TreeIs.Stands; if (swirls) Swirl_(f, k, false); if (tree != TreeIs.Stands || TreeMoves || gust > .02 || Math.Abs(tz - tzB) > .0015) { painted = null; TreePaint(f, k); if (swirls) Swirl_(f, k, true); return; }
            double hw = 192 * tz, hh = 392 * tz, ox = Math.Floor((tX - hw) * k) / k, oy = Math.Floor((h - hh) * k) / k; if (canvas == null || canvasZ != tz) { TreeDone(); canvas = new Flurry(new System.Drawing.Rectangle(0, 0, (int)(hw * 2 * k) + 2, (int)((hh + 30 * tz) * k) + 2)); canvasZ = tz; }
            if (painted == null || t - paintAt > .12 || t < paintAt) { paintAt = t; canvas.Begin(); double x = tX, y = tY; tX -= ox; tY -= oy; try { TreePaint(canvas, k); } finally { tX = x; tY = y; } painted = new Flurry.Sprite { W = canvas.Wide, H = canvas.High, Px = canvas.Page }; }
            f.Put(painted, ox * k + painted.W / 2.0, oy * k + painted.H / 2.0, 1); if (swirls) Swirl_(f, k, true);
        }
        void TreePaint(Flurry f, double k)
        {
            double bk = k * tzB, q = tz / tzB, flash = gust, warm = .55 + .10 * Math.Sin(t * 1.7) + .3 * flash; int light = TreeLight, look = lookB; bool plain = tree == TreeIs.Stands && Math.Abs(q - 1) < .002 && squash == 0; Func<double, double, Point> P_ = TreeAt; double air = plain ? 0 : Math.Max(0, h - corners.Max(p => P_(p[0], p[1]).Y)), near = Math.Max(0, 1 - air / 260);
            Action<Flurry.Sprite, double, double, double, double> set = (s, lx, up, a, solid) => { var p = P_(lx, up); if (plain && a == 0) f.Put(s, p.X * k, p.Y * k, solid); else f.Turn(s, p.X * k, p.Y * k, tA + a, q, q, solid); }; if (light == 4) warm *= .45;
            if (near > .02) { var pool = Wide_(-671000, 188, 32, bk, g => { g.PushTransform(new ScaleTransform(1, .16)); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150, 0xFF, 0xC0, 0x60), Color.FromArgb(0, 0xFF, 0xA0, 0x40)), null, new Point(), 186, 186); g.Pop(); }); if (plain) f.Put(pool, tX * k, (tY + Com * tz - 7) * k, warm); else f.Turn(pool, tX * k, (h - 7) * k, 0, q, q, warm * near); }
            set(Wide_(-671001, 138, 172, bk, g => g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(70, 0xFF, 0xC8, 0x78), Color.FromArgb(0, 0xFF, 0xA8, 0x58)), null, new Point(), 136, 170)), 0, 150, 0, warm);
            bool swirls = tree == TreeIs.Stands; set(Wide_(-671002, 34, 34, bk, g => g.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(0x7A, 0x50, 0x34), Color.FromRgb(0x3A, 0x22, 0x18), 0), null, new Rect(-9, -26, 18, 60), 3, 3)), 0, 26, 0, 1);
            for (int i = 0; i < Tiers; i++)
            {
                double up = TierUp(i), bx0 = Bend(up), lean = .05 * Math.Sin(t * 1.1 + i * .7) + .16 * gust * Math.Sin(t * 10 + i * .5), puff = q * (1 + .012 * Math.Sin(t * 1.6 + i)); if (plain && gust <= .02) { var p = P_(bx0, up - 4); f.Lean(Tier_(i, bk, look), p.X * k, p.Y * k, lean); } else { var p = P_(bx0, up + 8); f.Turn(Tier_(i, bk, look), p.X * k, p.Y * k, tA + lean, puff, q, 1, 0, -12 * bk); }
                if (light < 4) for (int j = 0; j < 9; j++) { double a = (j + i * .37) * .698 + i * 2.1, z = Math.Cos(a); if (z < -.05) continue; double half = TreeHalf(up + 4) * .90; var p = P_(bx0 + Math.Sin(a) * half, up - 10 - 5 * z + 8 * Math.Abs(Math.Sin(a)) * lean); int c = bulbs[light][(i * 3 + j) % 5]; double on = Math.Min(1, .30 + .70 * Math.Pow(.5 + .5 * Math.Sin(t * 1.5 + i * .8 + j * 2.3), 2) + flash); f.Put(Glow_(c, (5 + 7 * on) * tz), p.X * k, p.Y * k, .35 + .65 * on); if ((i + j) % 5 == 0) f.Put(Glow_(c, 22 * tz), p.X * k, p.Y * k, .22 * on); }
                for (int n = 0; n < balls.Count; n++) { var b = balls[n]; if (Off(n) || !(-b[1] >= up - 14 && (-b[1] < up + 13 || i == Tiers - 1) || i == 0 && -b[1] < up - 14)) continue; double swing = .22 * Math.Sin(t * 1.9 + b[0]) + .7 * gust * Math.Sin(t * 9 + b[0]); var p = P_(b[0] + Bend(-b[1]), 9 - b[1]); Ball_1(f, k, (int)b[2], p, tA * .35 + swing, bk, q); p = P_(b[0] + Bend(-b[1]) - 2.6, 2.8 - b[1]); f.Put(Glow_(2, (3 + 2 * Math.Sin(t * 3 + b[0])) * tz), p.X * k, p.Y * k, .6); }
            }
            double beat = .8 + .2 * Math.Sin(t * 2.4) + .5 * flash + (swirls && swirl > 5.4 && swirl < 6.6 ? .8 * (1 - (swirl - 5.4) / 1.2) : 0); if (!Off(-1)) Star(f, k, P_(Bend(300), 296), tA + .10 * Math.Sin(t * 1.3), beat, bk, q, 1);
            foreach (var x in fallen) { var p = new Point(x.X, x.Y); if (x.B < 0) Star(f, k, p, x.A, x.Home >= 0 ? beat : .7, bk, q, x.Home >= 0 ? 1 : .55); else Ball_1(f, k, (int)balls[x.B][2], new Point(p.X, p.Y - 9 * tz * Math.Cos(x.A)), x.A, bk, q); if (x.Home > 0) f.Put(Glow_(0, 15 * tz), p.X * k, p.Y * k, .8); }
        }
        void Ball_1(Flurry f, double k, int c, Point p, double a, double bk, double q) { f.Turn(Wide_(-673100 - c, 15, 15, bk, g => Ball(g, c)), p.X * k, p.Y * k, a, q, q, 1, 0, -9 * bk); }
        void Star(Flurry f, double k, Point p, double a, double beat, double bk, double q, double lit)
        {
            if (beat > .5 && lit > .9) f.Turn(Wide_(-672000, 92, 92, bk, g => { for (int i = 0; i < 8; i++) { g.PushTransform(new RotateTransform(i * 45)); g.DrawGeometry(new LinearGradientBrush(Color.FromArgb((byte)(i % 2 == 0 ? 150 : 80), 0xFF, 0xF0, 0xB8), Color.FromArgb(0, 0xFF, 0xD0, 0x60), new Point(.5, 1), new Point(.5, 0)), null, G(i % 2 == 0 ? "M-2.6 0 L0 -90 L2.6 0 Z" : "M-2 0 L0 -56 L2 0 Z")); g.Pop(); } }), p.X * k, p.Y * k, t * .12, q * (.6 + .4 * beat), q * (.6 + .4 * beat), Math.Min(1, beat * .8)); f.Put(Glow_(0, 40 * tz), p.X * k, p.Y * k, Math.Min(1, beat * .75) * lit);
            f.Turn(Wide_(-673000, 24, 24, bk * 1.4, g => { var star = G("M0 -21 L5.4 -7.2 L20 -6.5 L8.6 2.7 L12.4 17 L0 8.8 L-12.4 17 L-8.6 2.7 L-20 -6.5 L-5.4 -7.2 Z"); g.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0xFF, 0xF8, 0xD0), Color.FromRgb(0xFF, 0xB4, 0x1E), 80), P(0xFFFFFBE6, 1), star); foreach (string s in new[] { "M0 -21 L0 0 L5.4 -7.2 Z", "M20 -6.5 L0 0 L8.6 2.7 Z", "M12.4 17 L0 0 L0 8.8 Z", "M-12.4 17 L0 0 L-8.6 2.7 Z", "M-20 -6.5 L0 0 L-5.4 -7.2 Z" }) g.DrawGeometry(S(0x38B86A00), null, G(s)); }), p.X * k, p.Y * k, a, q * (1 + .06 * beat) / 1.4 * (lit > .9 ? .72 + .28 * Math.Abs(Math.Cos(t * .55)) : 1), q * (1 + .06 * beat) / 1.4, 1);
        }
    }
}
