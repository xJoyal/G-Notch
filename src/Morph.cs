using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Media;

// How a window goes when you minimize it: it shrinks, pours into its dock icon like a genie, turns to dust, crumbles into snow, or burns away. Worked out dot by dot from its last picture.
static class Morph
{
    public static readonly string[] Names = { "Shrink", "Genie", "Dust", "Snow", "Burn" }; public static int Style { get { return (int)Settings.Num("dock.leave", 1, 0, Names.Length - 1); } }
    internal static double Long(int style) { return style == 1 ? .50 : style == 4 ? .85 : .80; }
    static double S(double a, double b, double x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }
    static float[] rough; const int N = 256;
    // clouds that repeat, 0 to 1, evenly spread
    static float[] Rough { get { if (rough != null) return rough; var r = new Random(5); var o = new float[N * N]; foreach (int f in new[] { 6, 13, 29, 64 }) { var g = new float[f * f]; for (int i = 0; i < g.Length; i++) g[i] = (float)r.NextDouble(); float k = 1f / f; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { double u = (double)x / N * f, v = (double)y / N * f; int a = (int)u, b = (int)v; double p = S(0, 1, u - a), q = S(0, 1, v - b); double top = g[b * f + a] + (g[b * f + (a + 1) % f] - g[b * f + a]) * p, low = g[(b + 1) % f * f + a] + (g[(b + 1) % f * f + (a + 1) % f] - g[(b + 1) % f * f + a]) * p; o[y * N + x] += (float)((top + (low - top) * q) * k); } } var sorted = o.OrderBy(z => z).ToArray(); float lo = sorted[o.Length / 50], hi = sorted[o.Length - o.Length / 50]; for (int i = 0; i < o.Length; i++) o[i] = Math.Max(0, Math.Min(1, (o[i] - lo) / (hi - lo))); return rough = o; } }

    // pic: w x h dots of the window, that stood at l, t on the page (pw x ph); ix, iy, iw: the middle, the upper edge and the width of its icon; p: 0 to 1. Gives the part of the page it touched
    internal static int[] Draw(int style, int[] pic, int w, int h, int l, int t, int[] page, int pw, int ph, int ix, int iy, int iw, double p, int side = 0)
    {
        if (p >= 1) return null; if (p <= 0) { for (int y = Math.Max(0, -t); y < h && t + y < ph; y++) { int a0 = Math.Max(0, -l), b0 = Math.Min(w, pw - l); if (b0 > a0) Array.Copy(pic, y * w + a0, page, (t + y) * pw + l + a0, b0 - a0); } return Box(l, t, l + w, t + h, pw, ph); }
        if (style == 1 && side > 0) return Aside(pic, w, h, l, t, page, pw, ph, ix, iy, iw, p, side == 1); if (style == 1) return Genie(pic, w, h, l, t, page, pw, ph, ix, iy, iw, p); if (style == 4) return Burn(pic, w, h, l, t, page, pw, ph, p); return Crumble(style == 3, pic, w, h, l, t, page, pw, ph, p);
    }
    static int[] Box(int l, int t, int r, int b, int pw, int ph) { l = Math.Max(0, l); t = Math.Max(0, t); r = Math.Min(pw, r); b = Math.Min(ph, b); return r > l && b > t ? new[] { l, t, r, b } : null; }

    // first its foot stretches down to the icon and its sides bend, then it runs through
    static int[] Genie(int[] pic, int w, int h, int l, int t, int[] page, int pw, int ph, int ix, int iy, int iw, double p)
    {
        iy = Math.Max(iy, t + h / 3); double bend = S(0, .46, p), run = Math.Pow(Math.Max(0, (p - .20) / .80), 1.55), path = iy - t, foot = t + h + (iy - (t + h)) * S(0, .40, p), tall = foot - t, top = t + run * path; int y0 = Math.Max(0, (int)top), y1 = Math.Min(ph, Math.Min(iy, (int)foot)); double seen = 1 - S(.90, 1, p); int solid = (int)(256 * seen);
        Parallel.For(y0, Math.Max(y0, y1), y => { double k = bend * S(0, 1, (y - t) / Math.Max(1, path)), a = l + (ix - iw * .5 - l) * k, b = l + w + (ix + iw * .5 - l - w) * k; int v = (int)((y - top) / tall * h); if (v < 0 || v >= h) return; int x0 = Math.Max(0, (int)a), x1 = Math.Min(pw, (int)Math.Ceiling(b)); long step = (long)(w / Math.Max(1, b - a) * 65536), at = (long)((x0 - a) * w / Math.Max(1, b - a) * 65536); int row = v * w; for (int x = x0; x < x1; x++, at += step) { int u = (int)(at >> 16); if (u < 0 || u >= w) continue; page[y * pw + x] = Fade(pic[row + u], solid); } });
        return Box(Math.Min(l, ix - iw), y0, Math.Max(l + w, ix + iw), y1, pw, ph);
    }
    // the same towards a dock at the left or the right: ix is the edge of the icon that looks at the window, iy its middle, ih its height
    static int[] Aside(int[] pic, int w, int h, int l, int t, int[] page, int pw, int ph, int ix, int iy, int ih, double p, bool left)
    {
        double bend = S(0, .46, p), run = Math.Pow(Math.Max(0, (p - .20) / .80), 1.55), path = Math.Max(w / 3.0, left ? l + w - ix : ix - l), foot = w + (path - w) * S(0, .40, p), at = run * path; int solid = (int)(256 * (1 - S(.90, 1, p))), far = (int)Math.Min(path, foot), near = (int)at, start = left ? l + w - 1 : l;
        Parallel.For(near, Math.Max(near, far), i => { int x = left ? start - i : start + i; if (x < 0 || x >= pw) return; double k = bend * S(0, 1, i / path), a = t + (iy - ih * .5 - t) * k, b = t + h + (iy + ih * .5 - t - h) * k; int v = (int)((i - at) / foot * w); if (v < 0 || v >= w) return; int col = left ? w - 1 - v : v, y0 = Math.Max(0, (int)a), y1 = Math.Min(ph, (int)Math.Ceiling(b)); long step = (long)(h / Math.Max(1, b - a) * 65536), q = (long)((y0 - a) * h / Math.Max(1, b - a) * 65536); for (int y = y0; y < y1; y++, q += step) { int u = (int)(q >> 16); if (u < 0 || u >= h) continue; page[y * pw + x] = Fade(pic[u * w + col], solid); } });
        return Box(left ? start - far : start + near, Math.Min(t, iy - ih), left ? start - near + 1 : start + far + 1, Math.Max(t + h, iy + ih), pw, ph);
    }
    static int Fade(int c, int a) { uint u = (uint)c; return a >= 256 ? c : (int)(((u & 0xFF00FF) * (uint)a >> 8 & 0xFF00FF) | ((u >> 8 & 0xFF00FF) * (uint)a & 0xFF00FF00)); }
    static int Blend(int a, int b, double k) { Func<int, int> f = s => { int x = a >> s & 255, y = b >> s & 255; return (int)(x + (y - x) * k) << s; }; return unchecked((int)0xFF000000) | f(16) | f(8) | f(0); }

    // little squares that let go one after the other: blown away as dust, or falling as snow
    static int[] Crumble(bool snow, int[] pic, int w, int h, int l, int t, int[] page, int pw, int ph, double p)
    {
        int q = snow ? 7 : 5, cols = (w + q - 1) / q, rows = (h + q - 1) / q; var n = Rough; int minX = pw, minY = ph, maxX = 0, maxY = 0; object key = new object();
        Parallel.For(0, rows, () => new[] { pw, ph, 0, 0 }, (j, st, box) =>
        {
            for (int i = 0; i < cols; i++)
            {
                double z = .62 * n[(j * 3 % N) * N + (i * 2 + j) % N] + .38 * n[((j * 5 + i * 3) % N) * N + (i * 7 + 60) % N], far = snow ? .55 * (1 - (double)j / rows) + .45 * z : .62 * (1 - (double)i / cols) + .38 * z, age = (p - far * .58) / .42; int sx = i * q, sy = j * q, ww = Math.Min(q, w - sx), hh = Math.Min(q, h - sy); if (age >= 1) continue; int x = l + sx, y = t + sy, size = q, solid = 256; double white = 0;
                if (age > 0) { double s = n[(j * 13 % N) * N + i * 11 % N] - .5, r = n[(j * 3 % N) * N + (i * 17 + 90) % N] - .5; if (snow) { x += (int)(s * 130 * age + 9 * Math.Sin(age * 9 + z * 20)); y += (int)(330 * age * age + 60 * r * age); white = Math.Min(1, age * 2.6); size = Math.Max(2, (int)(q * (1 - .55 * age))); solid = (int)(256 * (1 - age * age)); } else { x += (int)((170 + 260 * (s + .5)) * age * age + 40 * age); y += (int)(-120 * age * (.4 + z) + 90 * r * age + 14 * Math.Sin(age * 7 + z * 30)); size = Math.Max(1, (int)(q * (1 - .6 * age))); solid = (int)(256 * (1 - age)); } }
                int c0 = 0; if (age > 0) { c0 = pic[Math.Min(h - 1, sy + q / 2) * w + Math.Min(w - 1, sx + q / 2)]; if (white > 0) c0 = Blend(c0, unchecked((int)0xFFF4F9FF), white); c0 = Fade(c0, solid); ww = hh = size; }
                for (int b = 0; b < hh; b++) { int yy = y + b; if (yy < 0 || yy >= ph) continue; for (int a = 0; a < ww; a++) { int xx = x + a; if (xx < 0 || xx >= pw) continue; page[yy * pw + xx] = age > 0 ? c0 : pic[(sy + b) * w + sx + a]; } } if (x < box[0]) box[0] = x; if (y < box[1]) box[1] = y; if (x + ww > box[2]) box[2] = x + ww; if (y + hh > box[3]) box[3] = y + hh;
            }
            return box;
        }, box => { lock (key) { minX = Math.Min(minX, box[0]); minY = Math.Min(minY, box[1]); maxX = Math.Max(maxX, box[2]); maxY = Math.Max(maxY, box[3]); } }); return Box(minX, minY, maxX, maxY, pw, ph);
    }

    // from below, with a glowing edge, charred before it
    static int[] Burn(int[] pic, int w, int h, int l, int t, int[] page, int pw, int ph, double p)
    {
        var n = Rough; double at = p * 1.32 - .10; Parallel.For(Math.Max(0, -t), Math.Min(h, ph - t), y =>
        {
            double up = 1 - (double)y / h; for (int x = Math.Max(0, -l); x < w && l + x < pw; x++)
            {
                double z = .40 * n[(y * 9 / 32 % N) * N + (x * 9 / 32 + y / 9) % N] + .18 * n[((y * 7 / 8 + x / 3) % N) * N + (x * 7 / 8 + 70) % N] + .42 * up, d = z - at; if (d < 0) continue; int c = pic[y * w + x]; if (d < .075) { double k = d / .075; int fire = k < .22 ? unchecked((int)0xFFFFF6C8) : k < .45 ? unchecked((int)0xFFFFC23A) : k < .72 ? unchecked((int)0xFFFF6A14) : unchecked((int)0xFFB02408); c = k > .72 ? Blend(fire, unchecked((int)0xFF14090A), (k - .72) / .28) : fire; } else if (d < .19) c = Blend(unchecked((int)0xFF14090A), c, (d - .075) / .115); page[(t + y) * pw + l + x] = c;
            }
        }); return Box(l, t, l + w, t + h, pw, ph);
    }

    // the picture as it is on the screen now, and the way out; done: when nothing of it is left
    internal static bool Play(int style, IntPtr window, System.Drawing.Rectangle at, Zoom.RECT icon, Action ready, Action done)
    {
        var r = System.Drawing.Rectangle.Intersect(Scr.Px, at); var s = Page_(style, r, icon); if (r.Width < 60 || r.Height < 40) return false; int[] pic = new int[r.Width * r.Height]; Flurry f;
        try
        {
            using (var b = new System.Drawing.Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) { using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(r.Location, System.Drawing.Point.Empty, r.Size); var d = b.LockBits(new System.Drawing.Rectangle(0, 0, r.Width, r.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, b.PixelFormat); System.Runtime.InteropServices.Marshal.Copy(d.Scan0, pic, 0, pic.Length); b.UnlockBits(d); } for (int i = 0; i < pic.Length; i++) pic[i] |= unchecked((int)0xFF000000);
            f = new Flurry(s) { Seen = 1 }; f.Show();
        }
        catch (Exception e) { App.Log("morph: " + e.Message); return false; }
        int side = Settings.DockSide, ix = (side == 1 ? icon.Right : side == 2 ? icon.Left : (icon.Left + icon.Right) / 2) - s.Left, iy = (side == 0 ? icon.Top : (icon.Top + icon.Bottom) / 2) - s.Top, iw = Math.Max(12, side == 0 ? icon.Right - icon.Left : icon.Bottom - icon.Top); Action<double> show = p => { f.Begin(); f.Touch(Draw(style, pic, r.Width, r.Height, r.Left - s.Left, r.Top - s.Top, f.Page, s.Width, s.Height, ix, iy, iw, p, side)); f.End(); }; show(0); ready(); Keep(window, pic, r); forget.Stop(); forget.Start(); if (style == 3) Season.Crumbs(r);
        var clock = System.Diagnostics.Stopwatch.StartNew(); EventHandler tick = null; bool over = false; tick = (o, e) => { double p = clock.Elapsed.TotalSeconds / Long(style); if (over) return; try { show(Math.Min(1, p)); } catch (Exception x) { App.Log("morph: " + x.Message); p = 1; } if (p < 1) return; over = true; CompositionTarget.Rendering -= tick; f.Dispose(); done(); }; CompositionTarget.Rendering += tick; return true;
    }
    // the pictures of the last windows that went, for ten minutes: so each can come back the way it left. The oldest goes first
    static void Keep(IntPtr w, int[] pic, System.Drawing.Rectangle at) { kept.Remove(w); while (kept.Count >= (LightMode.Saving ? 1 : 4)) kept.Remove(order.First(kept.ContainsKey)); order.Remove(w); order.RemoveAll(q => !kept.ContainsKey(q)); order.Add(w); kept[w] = Tuple.Create(pic, at); }
    // the genie needs only the window, its icon and what lies between; dust and snow fly wide
    static System.Drawing.Rectangle Page_(int style, System.Drawing.Rectangle r, Zoom.RECT icon) { return style == 1 ? Zoom.Way(new Zoom.RECT { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom }, icon, Scr.Px) : Scr.Px; }
    static readonly Dictionary<IntPtr, Tuple<int[], System.Drawing.Rectangle>> kept = new Dictionary<IntPtr, Tuple<int[], System.Drawing.Rectangle>>(); static readonly List<IntPtr> order = new List<IntPtr>(); static readonly System.Windows.Threading.DispatcherTimer forget = Forget(); static System.Windows.Threading.DispatcherTimer Forget() { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(10) }; t.Tick += (s, e) => { t.Stop(); kept.Clear(); order.Clear(); }; return t; }
    internal static bool Has(IntPtr w, System.Drawing.Rectangle at) { return Style > 0 && Motions.Full && kept.ContainsKey(w) && Near(System.Drawing.Rectangle.Intersect(Scr.Px, at), kept[w].Item2); }
    // the same place: Windows counts a border you cannot see, up to a dozen pixels wide
    internal static bool Near(System.Drawing.Rectangle a, System.Drawing.Rectangle b) { return Math.Abs(a.Left - b.Left) < 14 && Math.Abs(a.Top - b.Top) < 14 && Math.Abs(a.Right - b.Right) < 14 && Math.Abs(a.Bottom - b.Bottom) < 14; }
    // backwards; bring: the window itself appears under its picture, which then fades
    internal static bool Return(IntPtr window, Zoom.RECT icon, Action bring, Action done)
    {
        var was = kept[window]; kept.Remove(window); int style = Style; var s = Page_(style, was.Item2, icon); Flurry f; try { f = new Flurry(s) { Seen = 1 }; f.Show(); } catch (Exception e) { App.Log("morph: " + e.Message); return false; } var pic = was.Item1; var r = was.Item2; int side = Settings.DockSide, ix = (side == 1 ? icon.Right : side == 2 ? icon.Left : (icon.Left + icon.Right) / 2) - s.Left, iy = (side == 0 ? icon.Top : (icon.Top + icon.Bottom) / 2) - s.Top, iw = Math.Max(12, side == 0 ? icon.Right - icon.Left : icon.Bottom - icon.Top);
        double lasts = Long(style) * .85; var clock = System.Diagnostics.Stopwatch.StartNew(); bool there = false, sure = false; EventHandler tick = null; tick = (o, e) =>
        {
            double t = clock.Elapsed.TotalSeconds; try { if (!there) { double p = 1 - t / lasts; f.Begin(); f.Touch(Draw(style, pic, r.Width, r.Height, r.Left - s.Left, r.Top - s.Top, f.Page, s.Width, s.Height, ix, iy, iw, Math.Max(0, Math.Min(.985, p)), side)); f.End(); if (p <= 0) { there = true; bring(); } return; } } catch (Exception x) { App.Log("morph: " + x.Message); if (!there) bring(); there = true; }
            if (!sure) { if (t - lasts < 1.2 && !Native.InSight(window)) return; sure = true; lasts = t - Math.Min(.12, t - lasts); }   // the picture goes only when the window itself is there
            double after = t - lasts; if (after < .30) return; f.Seen = Math.Max(0, 1 - (after - .30) / .14); f.End(); if (after < .46) return; CompositionTarget.Rendering -= tick; f.Dispose(); done();
        }; CompositionTarget.Rendering += tick; return true;
    }
    // four frames of each, for looking at
    internal static void Picture(string file)
    {
        const int W = 640, H = 420; var v = new DrawingVisual(); using (var g = v.RenderOpen()) { g.DrawRectangle(Mat.S(Color.FromRgb(0xF4, 0xF6, 0xFA)), null, new System.Windows.Rect(0, 0, 380, 230)); g.DrawRectangle(Mat.S(Color.FromRgb(0x2A, 0x34, 0x4C)), null, new System.Windows.Rect(0, 0, 380, 26)); for (int i = 0; i < 3; i++) g.DrawEllipse(Mat.S(new[] { Color.FromRgb(255, 95, 87), Color.FromRgb(254, 188, 46), Color.FromRgb(40, 200, 64) }[i]), null, new System.Windows.Point(16 + i * 18, 13), 5.5, 5.5); g.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x4D, 0xA6, 0xFF), Color.FromRgb(0xFF, 0x7A, 0xC8), 30), null, new System.Windows.Rect(20, 46, 150, 160)); for (int i = 0; i < 8; i++) g.DrawRectangle(Mat.S(Color.FromRgb(0x9A, 0xA6, 0xBC)), null, new System.Windows.Rect(190, 50 + i * 19, 160 - i % 3 * 34, 8)); }
        var b = new System.Windows.Media.Imaging.RenderTargetBitmap(380, 230, 96, 96, PixelFormats.Pbgra32); b.Render(v); var pic = new int[380 * 230]; b.CopyPixels(pic, 380 * 4, 0); var all = new int[W * 4 * H * 4]; for (int st = 1; st < 5; st++) for (int j = 0; j < 4; j++) { var page = new int[W * H]; if (st == 1 && j > 1) Draw(1, pic, 380, 230, 190, 50, page, W, H, 40, 300, 40, .22 + (j - 2) * .26, 1); else Draw(st, pic, 380, 230, 70, 50, page, W, H, 430, 395, 40, .16 + j * .2); for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { uint c = (uint)page[y * W + x], k = 255 - (c >> 24); all[((st - 1) * H + y) * W * 4 + j * W + x] = unchecked((int)(0xFF000000 | ((c >> 16 & 255) + 24 * k / 255) << 16 | ((c >> 8 & 255) + 30 * k / 255) << 8 | ((c & 255) + 52 * k / 255))); } }
        var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(System.Windows.Media.Imaging.BitmapSource.Create(W * 4, H * 4, 96, 96, PixelFormats.Bgr32, null, all, W * 16))); using (var s = System.IO.File.Create(file)) e.Save(s);
    }
    public static IEnumerable<Orders.Order> Say(string q) { var m = Regex.Match(q, "^minimi[sz]e(?: with| like| to| into)?(?: a| an)? (shrink|genie|dust|snow|burn|fire)$", RegexOptions.IgnoreCase); if (!m.Success) yield break; string n = m.Groups[1].Value.ToLowerInvariant(); int i = n == "fire" ? 4 : Array.FindIndex(Names, x => x.ToLowerInvariant() == n); yield return new Orders.Order { Glyph = "\uE921", Text = "Minimize: " + Names[i], Kind = "How windows go into the dock", Act = () => Settings.Set("dock.leave", i) }; }
}

static partial class Zoom
{
    // the live picture stands where the window was; two frames later it is on the screen and can be taken
    static bool Fancy(IntPtr w, RECT from, RECT icon)
    {
        int style = Morph.Style; if (style == 0 || !Motions.Full || Private.Hidden(w)) return false; int frame = 0; EventHandler tick = null; tick = (s, e) => { if (++frame < 3) return; CompositionTarget.Rendering -= tick; Action clear = () => { if (thumb != IntPtr.Zero) DwmUnregisterThumbnail(thumb); thumb = IntPtr.Zero; HideOverlay(); }; if (!Morph.Play(style, w, System.Drawing.Rectangle.FromLTRB(from.Left, from.Top, from.Right, from.Bottom), icon, clear, () => End(w, null))) Run(from, icon, 255, 0, true, () => End(w, null)); }; CompositionTarget.Rendering += tick; return true;
    }
    static bool Back(IntPtr w, RECT to, RECT icon, Action bring) { if (!Morph.Has(w, System.Drawing.Rectangle.FromLTRB(to.Left, to.Top, to.Right, to.Bottom)) || Private.Hidden(w)) return false; busy = true; Transitions(w, false); if (Morph.Return(w, icon, bring, () => { busy = false; Transitions(w, true); })) return true; busy = false; Transitions(w, true); return false; }
}

partial class Season
{
    // a window crumbled there (in pixels): some of it really falls, and settles on what is below
    public static void Crumbs(System.Drawing.Rectangle r) { if (open != null && open.kind == 0) open.world.Crumb(r.X / Scr.K - Scr.L, r.Y / Scr.K - Scr.T, r.Width / Scr.K, r.Height / Scr.K); }
    internal partial class World { internal void Crumb(double x, double y, double ww, double hh) { for (int i = 0; i < 90 && all.Count < 700; i++) all.Add(new Bit { X = x + ww * r.NextDouble(), Y = y + hh * (.2 + .8 * r.NextDouble()), S = 2 + 3.5 * r.NextDouble(), U = (r.NextDouble() - .5) * 90, V = -20 + 50 * r.NextDouble(), P = r.NextDouble() * 6, Loose = true, Heavy = true }); } }
}
