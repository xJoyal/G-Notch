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
    [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; } [StructLayout(LayoutKind.Sequential, Pack = 1)] struct MIX { public byte Op, Flags, Alpha, Format; } [StructLayout(LayoutKind.Sequential)] struct BMI { public int Size, W, H; public short Planes, Bits; public int Comp, Img, Xp, Yp, Used, Imp, C; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT at, ref PT size, IntPtr src, ref PT from, int key, ref MIX m, int flags); [StructLayout(LayoutKind.Sequential)] struct BOX { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential)] struct INFO { public int Size; public IntPtr Dst, At, Big, Src, From; public int Key; public IntPtr Mix; public int Flags; public IntPtr Dirty; } [DllImport("user32.dll")] static extern bool UpdateLayeredWindowIndirect(IntPtr h, ref INFO i);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr d, ref BMI b, int use, out IntPtr bits, IntPtr s, int o); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
    internal class Sprite { public int W, H; public int[] Px; }   // colours already multiplied with how solid they are
    readonly int w, h, left, top; readonly int[] page; IntPtr dc, bmp, bits; readonly List<int[]> were = new List<int[]>(); readonly List<int[]> old = new List<int[]>(); double shown = -1; readonly IntPtr mem = Marshal.AllocHGlobal(64); public double Seen; internal int[] Page { get { return page; } }
    public Flurry(System.Drawing.Rectangle r)
    {
        left = r.X; top = r.Y; w = r.Width; h = r.Height; page = new int[w * h]; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Bounds = r;
        dc = CreateCompatibleDC(IntPtr.Zero); var b = new BMI { Size = 40, W = w, H = -h, Planes = 1, Bits = 32 }; bmp = CreateDIBSection(dc, ref b, 0, out bits, IntPtr.Zero, 0); if (bmp == IntPtr.Zero) throw new InvalidOperationException("no memory for the season"); SelectObject(dc, bmp);
    }
    protected override bool ShowWithoutActivation { get { return true; } } protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x8 | 0x08000000; return p; } }   // layered, clicks go through, no Alt+Tab, on top, never active
    protected override void Dispose(bool all) { if (dc != IntPtr.Zero) { Marshal.FreeHGlobal(mem); DeleteDC(dc); DeleteObject(bmp); dc = bmp = IntPtr.Zero; } base.Dispose(all); }

    public void Begin() { old.Clear(); foreach (var r in were) { for (int y = r[1]; y < r[3]; y++) Array.Clear(page, y * w + r[0], r[2] - r[0]); old.Add(r); } were.Clear(); }
    static readonly Sprite dot = new Sprite { W = 2, H = 2, Px = new int[4] };
    // a line two pixels wide; colour: how solid, red, green, blue
    public void Line(double x0, double y0, double x1, double y1, int colour) { uint a = (uint)colour >> 24; int c = (int)(a << 24 | (((uint)colour >> 16 & 255) * a / 255) << 16 | (((uint)colour >> 8 & 255) * a / 255) << 8 | ((uint)colour & 255) * a / 255); for (int i = 0; i < 4; i++) dot.Px[i] = c; int n = (int)Math.Ceiling(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) / 2); int l = w, t = h, r = 0, d = 0; for (int i = 0; i < n; i++) { var q = Blend(page, w, h, dot, (int)(x0 + (x1 - x0) * i / n), (int)(y0 + (y1 - y0) * i / n), 256); if (q == null) continue; l = Math.Min(l, q[0]); t = Math.Min(t, q[1]); r = Math.Max(r, q[2]); d = Math.Max(d, q[3]); } if (r <= l) return; were.Add(new[] { l, t, r, d }); }
    // snow on the ground: for each column of pixels how high it stands, smooth at the top, white above and bluish below
    public void Columns(Func<int, double> high)
    {
        int top = h; for (int x = 0; x < w; x++) { double v = Math.Min(h - 1, high(x)); if (v < .3) continue; int full = (int)v, y = h - full; if (y - 1 < top) top = y - 1; for (int q = y; q < h; q++) { int d = Math.Min(40, (q - y) * 2); page[q * w + x] = (int)(0xFF000000u | (uint)(250 - d) << 16 | (uint)(252 - d * 6 / 10) << 8 | 255); } uint e = (uint)((v - full) * 255); if (y > 0) page[(y - 1) * w + x] = (int)(e << 24 | e * 250 / 255 << 16 | e * 252 / 255 << 8 | e); }
        if (top >= h) return; top = Math.Max(0, top); were.Add(new[] { 0, top, w, h });
    }
    // x, y: its middle, in pixels
    public void Put(Sprite s, double x, double y, double solid) { int[] r = Blend(page, w, h, s, (int)Math.Round(x - s.W / 2.0), (int)Math.Round(y - s.H / 2.0), (int)(256 * Math.Max(0, Math.Min(1, solid)))); if (r == null) return; were.Add(r); }
    internal static int[] Blend(int[] page, int w, int h, Sprite s, int x, int y, int a)
    {
        int x0 = Math.Max(0, x), y0 = Math.Max(0, y), x1 = Math.Min(w, x + s.W), y1 = Math.Min(h, y + s.H); if (x0 >= x1 || y0 >= y1 || a <= 0) return null;
        for (int j = y0; j < y1; j++) { int o = j * w + x0, i = (j - y) * s.W + x0 - x; for (int k = x0; k < x1; k++, o++, i++) { uint c = (uint)s.Px[i]; if (c == 0) continue; if (a < 256) c = (uint)(((c & 0xFF00FF) * a >> 8 & 0xFF00FF) | ((c >> 8 & 0xFF00FF) * a & 0xFF00FF00)); uint d = (uint)page[o]; if (d != 0) { uint left = 256 - (c >> 24); c += ((d & 0xFF00FF) * left >> 8 & 0xFF00FF) | ((d >> 8 & 0xFF00FF) * left & 0xFF00FF00); } page[o] = (int)c; } } return new[] { x0, y0, x1, y1 };
    }
    // Only what changed goes to Windows, as few patches as can be: each one waits for Windows. The whole screen every time costs a third more.
    internal static List<int[]> Patches(IEnumerable<int[]> all, int side)
    {
        var o = new List<int[]>(); var at = new Dictionary<int, int[]>(); foreach (var r in all) { if (r[2] - r[0] > side || r[3] - r[1] > side) { o.Add(r); continue; } int key = (r[1] + r[3]) / 2 / side * 1000 + (r[0] + r[2]) / 2 / side; int[] q; if (!at.TryGetValue(key, out q)) { at[key] = q = new[] { r[0], r[1], r[2], r[3] }; o.Add(q); continue; } q[0] = Math.Min(q[0], r[0]); q[1] = Math.Min(q[1], r[1]); q[2] = Math.Max(q[2], r[2]); q[3] = Math.Max(q[3], r[3]); } return o;
    }
    public void End()
    {
        old.AddRange(were); double now = Math.Max(0, Math.Min(1, Seen)); var m = new MIX { Alpha = (byte)(255 * now), Format = 1 }; PT at = new PT { X = left, Y = top }, size = new PT { X = w, Y = h }, from = new PT();
        var list = Patches(old, 4000); foreach (var r in list) for (int y = r[1]; y < r[3]; y++) Marshal.Copy(page, y * w + r[0], bits + (y * w + r[0]) * 4, r[2] - r[0]);
        if (shown != now) { shown = now; UpdateLayeredWindow(Handle, IntPtr.Zero, ref at, ref size, dc, ref from, 0, ref m, 2); return; }
        Marshal.StructureToPtr(at, mem, false); Marshal.StructureToPtr(size, mem + 8, false); Marshal.StructureToPtr(from, mem + 16, false); Marshal.StructureToPtr(m, mem + 24, false); var i = new INFO { Size = Marshal.SizeOf(typeof(INFO)), At = mem, Big = mem + 8, Src = dc, From = mem + 16, Mix = mem + 24, Flags = 2, Dirty = mem + 32 };
        foreach (var r in list) { Marshal.StructureToPtr(new BOX { L = r[0], T = r[1], R = r[2], B = r[3] }, mem + 32, false); if (!UpdateLayeredWindowIndirect(Handle, ref i)) { shown = -1; break; } }
    }
    // a small drawing as a sprite: half is how far it reaches from its middle, k how many pixels a point has
    internal static Sprite Make(double half, double k, Action<DrawingContext> draw) { int n = Math.Max(2, (int)Math.Ceiling(half * 2 * k)); var v = new DrawingVisual(); using (var g = v.RenderOpen()) { g.PushTransform(new MatrixTransform(k, 0, 0, k, n / 2.0, n / 2.0)); draw(g); g.Pop(); } var b = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); b.Render(v); var s = new Sprite { W = n, H = n, Px = new int[n * n] }; b.CopyPixels(s.Px, n * 4, 0); return s; }
}
