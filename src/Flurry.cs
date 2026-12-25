using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Many small pictures over the whole screen, moved thirty times a second: they are copied into the window's own memory, and only where they were and are. Drawn the usual way the same costs five times as much.
class Flurry : Form
{
    [StructLayout(LayoutKind.Sequential)] struct BMI { public int Size, W, H; public short Planes, Bits; public int Comp, Img, Xp, Yp, Used, Imp, C; }
    [StructLayout(LayoutKind.Sequential)] struct BLUR { public int Flags; public bool On; public IntPtr Rgn; public bool Max; } [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(IntPtr h, ref BLUR b); [DllImport("gdi32.dll")] static extern uint GdiSetBatchLimit(uint n); [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b); [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags); [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d); [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint op);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr d, ref BMI b, int use, out IntPtr bits, IntPtr s, int o); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
    internal class Sprite { public int W, H; public int[] Px; }   // colours already multiplied with how solid they are
    readonly int w, h, left, top; readonly int[] page; GCHandle pinned; IntPtr dc, bmp, bits; readonly List<int[]> were = new List<int[]>(); readonly List<int[]> old = new List<int[]>(); double shown = -1; public double Seen; internal int[] Page { get { return page; } } internal int Wide { get { return w; } } internal int High { get { return h; } }
    public Flurry(System.Drawing.Rectangle r)
    {
        left = r.X; top = r.Y; w = r.Width; h = r.Height; page = new int[w * h]; pinned = GCHandle.Alloc(page, GCHandleType.Pinned); FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Bounds = r;
        dc = CreateCompatibleDC(IntPtr.Zero); var b = new BMI { Size = 40, W = w, H = -h, Planes = 1, Bits = 32 }; SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true); bmp = CreateDIBSection(dc, ref b, 0, out bits, IntPtr.Zero, 0); if (bmp == IntPtr.Zero) throw new InvalidOperationException("no memory for the season"); SelectObject(dc, bmp);
    }
    // see-through where the picture is, as a window whose blur lies nowhere: so patches can be copied into it, which a window made for UpdateLayeredWindow does not take
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); var none = CreateRectRgn(0, 0, -1, -1); var b = new BLUR { Flags = 3, On = true, Rgn = none }; DwmEnableBlurBehindWindow(Handle, ref b); DeleteObject(none); SetLayeredWindowAttributes(Handle, 0, 0, 2); }
    protected override void OnPaint(PaintEventArgs e) { var d = e.Graphics.GetHdc(); BitBlt(d, 0, 0, w, h, dc, 0, 0, 0xCC0020); e.Graphics.ReleaseHdc(d); }
    protected override bool ShowWithoutActivation { get { return true; } } protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8 | 0x08000000; return p; } }   // layered, clicks go through, no Alt+Tab, on top, never active
    protected override void Dispose(bool all) { if (dc != IntPtr.Zero) { DeleteDC(dc); DeleteObject(bmp); dc = bmp = IntPtr.Zero; pinned.Free(); } base.Dispose(all); }

    // the same place in the corner as Zoom.Look, for the window dust and genies are drawn in
    internal static void Look()
    {
        var r = new System.Drawing.Rectangle(Scr.Px.Right - 60, Scr.Px.Top + 300, 40, 40); Func<double> light = () => { using (var b = new System.Drawing.Bitmap(40, 40)) { using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(r.Location, System.Drawing.Point.Empty, r.Size); double sum = 0; for (int y = 0; y < 40; y += 4) for (int x = 0; x < 40; x += 4) { var c = b.GetPixel(x, y); sum += (c.R + c.G + c.B) / 3.0; } return sum / 100; } };
        double was = light(); var f = new Flurry(r); f.Seen = 1; f.Show(); f.Begin(); f.End(); string all = ""; int n = 0; EventHandler tick = null; tick = (s, e) => { n++; all += " " + light().ToString("0"); f.Begin(); f.End(); if (n < 10) return; CompositionTarget.Rendering -= tick; f.Dispose(); App.Log("canvas: before " + was.ToString("0") + ", then" + all); }; CompositionTarget.Rendering += tick;
    }

    public void Touch(int[] r) { if (r != null) were.Add(r); }   // drawn into the page from outside
    public void Begin() { old.Clear(); foreach (var r in were) { for (int y = r[1]; y < r[3]; y++) Array.Clear(page, y * w + r[0], r[2] - r[0]); old.Add(r); } were.Clear(); }
    // a line two pixels wide, over what is there; colour: how solid, red, green, blue
    public void Line(double x0, double y0, double x1, double y1, int colour)
    {
        uint a = (uint)colour >> 24; int c = (int)(a << 24 | (((uint)colour >> 16 & 255) * a / 255) << 16 | (((uint)colour >> 8 & 255) * a / 255) << 8 | ((uint)colour & 255) * a / 255), n = (int)Math.Ceiling(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0))), l = w, t = h, r = 0, d = 0;
        for (int i = 0; i < n; i++) { int x = (int)(x0 + (x1 - x0) * i / n), y = (int)(y0 + (y1 - y0) * i / n); if (x < 0 || y < 0 || x >= w - 1 || y >= h - 1) continue; int o = y * w + x; page[o] = page[o + 1] = page[o + w] = page[o + w + 1] = c; if (x < l) l = x; if (y < t) t = y; if (x + 2 > r) r = x + 2; if (y + 2 > d) d = y + 2; } if (r > l) were.Add(new[] { l, t, r, d });
    }
    // snow that lies on something, between two columns of pixels and above foot: how high it stands at each, smooth at the top, white above and bluish below
    public void Columns(int l, int r, int foot, Func<int, double> high)
    {
        l = Math.Max(0, l); r = Math.Min(w, r); foot = Math.Min(h, foot); int top = foot; for (int x = l; x < r; x++) { double v = Math.Min(foot - 1, high(x)); if (v < .3) continue; int full = (int)v, y = foot - full; if (y - 1 < top) top = y - 1; for (int q = y; q < foot; q++) { int d = Math.Min(40, (q - y) * 2); page[q * w + x] = (int)(0xFF000000u | (uint)(250 - d) << 16 | (uint)(252 - d * 6 / 10) << 8 | 255); } uint e = (uint)((v - full) * 255); if (y > 0) page[(y - 1) * w + x] = (int)(e << 24 | e * 250 / 255 << 16 | e * 252 / 255 << 8 | e); }
        if (top < foot) were.Add(new[] { l, Math.Max(0, top), r, foot });
    }
    // x, y: its middle, in pixels
    public void Put(Sprite s, double x, double y, double solid) { int[] r = Blend(page, w, h, s, (int)Math.Round(x - s.W / 2.0), (int)Math.Round(y - s.H / 2.0), (int)(256 * Math.Max(0, Math.Min(1, solid)))); if (r == null) return; were.Add(r); }
    internal static int[] Blend(int[] page, int w, int h, Sprite s, int x, int y, int a)
    {
        int x0 = Math.Max(0, x), y0 = Math.Max(0, y), x1 = Math.Min(w, x + s.W), y1 = Math.Min(h, y + s.H); if (x0 >= x1 || y0 >= y1 || a <= 0) return null;
        for (int j = y0; j < y1; j++) { int o = j * w + x0, i = (j - y) * s.W + x0 - x; for (int k = x0; k < x1; k++, o++, i++) { uint c = (uint)s.Px[i]; if (c == 0) continue; if (c >= 0xFF000000 && a >= 256) { page[o] = (int)c; continue; } if (a < 256) c = (uint)(((c & 0xFF00FF) * a >> 8 & 0xFF00FF) | ((c >> 8 & 0xFF00FF) * a & 0xFF00FF00)); uint d = (uint)page[o]; if (d != 0) { uint left = 256 - (c >> 24); c += ((d & 0xFF00FF) * left >> 8 & 0xFF00FF) | ((d >> 8 & 0xFF00FF) * left & 0xFF00FF00); } page[o] = (int)c; } } return new[] { x0, y0, x1, y1 };
    }
    // Only what changed goes to Windows, in patches of neighbours, all in one batch: 3 ms a picture, where handing over the whole screen took 11.
    internal static List<int[]> Patches(IEnumerable<int[]> all, int side)
    {
        var o = new List<int[]>(); var at = new Dictionary<int, int[]>(); foreach (var r in all) { if (r[2] - r[0] > side || r[3] - r[1] > side) { o.Add(r); continue; } int key = (r[1] + r[3]) / 2 / side * 1000 + (r[0] + r[2]) / 2 / side; int[] q; if (!at.TryGetValue(key, out q)) { at[key] = q = new[] { r[0], r[1], r[2], r[3] }; o.Add(q); continue; } q[0] = Math.Min(q[0], r[0]); q[1] = Math.Min(q[1], r[1]); q[2] = Math.Max(q[2], r[2]); q[3] = Math.Max(q[3], r[3]); } return o;
    }
    // leaning a little: each column a bit higher or lower than the last. A third of what Turn costs; for slow sways
    public void Lean(Sprite s, double x, double y, double lean)
    {
        int W = s.W, H = s.H, l = (int)Math.Round(x - W / 2.0), t = (int)Math.Round(y - H / 2.0), most = 0; var shift = new int[W]; for (int i = 0; i < W; i++) { shift[i] = (int)Math.Round((i - W / 2.0) * lean); most = Math.Max(most, Math.Abs(shift[i])); } int x0 = Math.Max(0, -l), x1 = Math.Min(W, w - l), y0 = Math.Max(0, t - most), y1 = Math.Min(h, t + H + most); if (x0 >= x1 || y0 >= y1) return; int[] px = s.Px;
        for (int j = y0; j < y1; j++) { int o = j * w + l; for (int i = x0; i < x1; i++) { int v = j - t - shift[i]; if ((uint)v >= (uint)H) continue; uint c = (uint)px[v * W + i]; if (c == 0) continue; if (c >= 0xFF000000) { page[o + i] = (int)c; continue; } uint d = (uint)page[o + i], left = 256 - (c >> 24); page[o + i] = (int)(c + ((d & 0xFF00FF) * left >> 8 & 0xFF00FF | (d >> 8 & 0xFF00FF) * left & 0xFF00FF00)); } } were.Add(new[] { l + x0, y0, l + x1, y1 });
    }
    // turned and sized while it is copied: x, y is where the point ox, oy of the sprite (from its middle, in its own pixels) comes to lie
    public void Turn(Sprite s, double x, double y, double angle, double sx, double sy, double solid, double ox = 0, double oy = 0)
    {
        if (solid <= .004 || Math.Abs(sx) < .02 || Math.Abs(sy) < .02) return; double c = Math.Cos(angle), n = Math.Sin(angle), l = 1e9, t = 1e9, r = -1e9, d = -1e9; foreach (int i in new[] { 0, 1, 2, 3 }) { double u = ((i & 1) * s.W - s.W / 2.0 - ox) * sx, v = ((i >> 1) * s.H - s.H / 2.0 - oy) * sy, X = x + u * c - v * n, Y = y + u * n + v * c; l = Math.Min(l, X); r = Math.Max(r, X); t = Math.Min(t, Y); d = Math.Max(d, Y); }
        int x0 = Math.Max(0, (int)l), y0 = Math.Max(0, (int)t), x1 = Math.Min(w, (int)Math.Ceiling(r) + 1), y1 = Math.Min(h, (int)Math.Ceiling(d) + 1); if (x0 >= x1 || y0 >= y1) return; int[] px = s.Px; int W = s.W, H = s.H, a = (int)(256 * Math.Min(1, solid)); double ux = c / sx, uy = n / sx, vx = -n / sy, vy = c / sy;
        for (int j = y0; j < y1; j++)
        {
            double qx = x0 + .5 - x, qy = j + .5 - y; int fu = (int)((qx * ux + qy * uy + W / 2.0 + ox - .5) * 256), fv = (int)((qx * vx + qy * vy + H / 2.0 + oy - .5) * 256), du = (int)(ux * 256), dv = (int)(vx * 256), o = j * w + x0; double eu = ux * 256 - du, ev = vx * 256 - dv, au = 0, av = 0;
            for (int i = x0; i < x1; i++, o++) { int gu = fu + (int)au, gv = fv + (int)av; fu += du; fv += dv; au += eu; av += ev; int iu = gu >> 8, iv = gv >> 8; if (iu < 0 || iv < 0 || iu >= W - 1 || iv >= H - 1) continue; int q = iv * W + iu; uint p0 = (uint)px[q], p1 = (uint)px[q + 1], p2 = (uint)px[q + W], p3 = (uint)px[q + W + 1]; if ((p0 | p1 | p2 | p3) == 0) continue; uint fx = (uint)(gu & 255), fy = (uint)(gv & 255); uint m0 = 256 - fx, rb = ((p0 & 0xFF00FF) * m0 + (p1 & 0xFF00FF) * fx) >> 8 & 0xFF00FF, ag = ((p0 >> 8 & 0xFF00FF) * m0 + (p1 >> 8 & 0xFF00FF) * fx) >> 8 & 0xFF00FF, rb2 = ((p2 & 0xFF00FF) * m0 + (p3 & 0xFF00FF) * fx) >> 8 & 0xFF00FF, ag2 = ((p2 >> 8 & 0xFF00FF) * m0 + (p3 >> 8 & 0xFF00FF) * fx) >> 8 & 0xFF00FF; rb = (rb * (256 - fy) + rb2 * fy) >> 8 & 0xFF00FF; ag = (ag * (256 - fy) + ag2 * fy) >> 8 & 0xFF00FF; if (a < 256) { rb = rb * (uint)a >> 8 & 0xFF00FF; ag = ag * (uint)a >> 8 & 0xFF00FF; } uint e = (uint)page[o], k = 256 - (ag >> 16); page[o] = (int)(rb + (((e & 0xFF00FF) * k) >> 8 & 0xFF00FF) | (ag << 8) + (((e >> 8 & 0xFF00FF) * k) & 0xFF00FF00)); }
        }
        were.Add(new[] { x0, y0, x1, y1 });
    }
    // Lying snow and most lights look as they did a moment ago: only the lines that differ are copied. t to d: which; false: none at all
    [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)] static extern int memcmp(IntPtr a, IntPtr b, UIntPtr n); [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr memcpy(IntPtr to, IntPtr from, UIntPtr n);
    internal static bool Fresh(IntPtr from, IntPtr to, int w, int l, int top, int n, int foot, out int t, out int d)
    {
        var len = new UIntPtr((uint)n * 4); Func<int, bool> same = y => { int o = (y * w + l) * 4; return memcmp(from + o, to + o, len) == 0; }; t = top; d = foot; while (t < d && same(t)) t++; if (t >= d) return false; while (d - 1 > t && same(d - 1)) d--; for (int y = t; y < d; y++) { int o = (y * w + l) * 4; memcpy(to + o, from + o, len); } return true;
    }
    // what hangs at the top and changes slowly: painted when fresh, otherwise the last picture of it is copied. Before anything else is drawn
    int[] strip; int foot_; internal void Strip(bool fresh, Action draw)
    {
        if (fresh || strip == null) { int from = were.Count, foot = 0; draw(); for (int i = from; i < were.Count; i++) foot = Math.Max(foot, were[i][3]); were.RemoveRange(from, were.Count - from); foot_ = Math.Min(h, foot); if (strip == null || strip.Length < foot_ * w) strip = new int[foot_ * w]; Buffer.BlockCopy(page, 0, strip, 0, foot_ * w * 4); } else Buffer.BlockCopy(strip, 0, page, 0, foot_ * w * 4);
        if (foot_ > 0) were.Add(new[] { 0, 0, w, foot_ });
    }
    double last, gap; int count; readonly System.Diagnostics.Stopwatch beat = System.Diagnostics.Stopwatch.StartNew();   // for a test: how many pictures a second, and the longest wait
    public void End()
    {
        if (App.Tracing) { double t = beat.Elapsed.TotalMilliseconds; if (count > 0) gap = Math.Max(gap, t - last); last = t; if (++count == 100) { App.Log("flurry " + w + "x" + h + ": " + (99000 / t).ToString("0.0") + " a second, longest gap " + gap.ToString("0") + " ms"); count = 0; gap = 0; beat.Restart(); } }
        old.AddRange(were); double now = Math.Max(0, Math.Min(1, Seen));
        uint few = GdiSetBatchLimit(1000); var to = GetDC(Handle); foreach (var r in Patches(old, 160)) for (int l = r[0]; l < r[2]; l += 160) { int n = Math.Min(160, r[2] - l), t, d; if (Fresh(pinned.AddrOfPinnedObject(), bits, w, l, r[1], n, r[3], out t, out d)) BitBlt(to, l, t, n, d - t, dc, l, t, 0xCC0020); } ReleaseDC(Handle, to); GdiSetBatchLimit(few);
        if (shown != now) { if (shown < 0) { Invalidate(); Update(); } shown = now; SetLayeredWindowAttributes(Handle, 0, (byte)(255 * now), 2); }   // a new window is white until it has painted itself once: only then it comes to sight
    }
    internal static Sprite Make(double hw, double hh, double k, Action<DrawingContext> draw) { int n = Math.Max(2, (int)Math.Ceiling(hw * 2 * k)), m = Math.Max(2, (int)Math.Ceiling(hh * 2 * k)); var v = new DrawingVisual(); using (var g = v.RenderOpen()) { g.PushTransform(new MatrixTransform(k, 0, 0, k, n / 2.0, m / 2.0)); draw(g); g.Pop(); } var b = new RenderTargetBitmap(n, m, 96, 96, PixelFormats.Pbgra32); b.Render(v); var s = new Sprite { W = n, H = m, Px = new int[n * m] }; b.CopyPixels(s.Px, n * 4, 0); return s; }
    // a small drawing as a sprite: half is how far it reaches from its middle, k how many pixels a point has
    internal static Sprite Make(double half, double k, Action<DrawingContext> draw) { int n = Math.Max(2, (int)Math.Ceiling(half * 2 * k)); var v = new DrawingVisual(); using (var g = v.RenderOpen()) { g.PushTransform(new MatrixTransform(k, 0, 0, k, n / 2.0, n / 2.0)); draw(g); g.Pop(); } var b = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); b.Render(v); var s = new Sprite { W = n, H = n, Px = new int[n * n] }; b.CopyPixels(s.Px, n * 4, 0); return s; }
}
