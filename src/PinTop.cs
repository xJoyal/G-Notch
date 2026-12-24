using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

// A window that stays above the others, with a thin line of light round it so you always see which one it is. The pin on its corner lets it go.
// What G-Notch pinned it also lets go when it ends; after a crash, at the next start.
static class PinTop
{
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags); [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    static readonly List<PinFrame> all = new List<PinFrame>(); public static int Count { get { return all.Count; } } const string Had = "pin.had";
    internal static bool Top(IntPtr h) { return (Native.GetWindowLong(h, Native.GWL_EXSTYLE) & 8) != 0; }
    internal static bool Set(IntPtr h, bool top) { SetWindowPos(h, (IntPtr)(top ? -1 : -2), 0, 0, 0, 0, 0x13); return Top(h) == top; }   // neither moved, sized nor made active
    static string Title(IntPtr w) { var s = new StringBuilder(160); Native.GetWindowText(w, s, 160); return s.ToString(); }
    static string Short(string n) { return n.Length > 40 ? n.Substring(0, 39) + "\u2026" : n; }

    public static void Start()
    {
        foreach (var p in Read(Settings.Get(Had, ""))) { uint pid; if (IsWindow(p.Item1)) { Native.GetWindowThreadProcessId(p.Item1, out pid); if (pid == p.Item2 && Top(p.Item1)) Set(p.Item1, false); } } Keep(); Application.Current.Exit += (s, e) => { foreach (var f in all.ToList()) Set(f.Target, false); if (all.Count > 0) Settings.Set(Had, ""); };
    }
    internal static List<Tuple<IntPtr, uint>> Read(string s) { return Regex.Matches(s ?? "", @"(\d+):(\d+)").Cast<Match>().Select(m => { long h; uint p; return long.TryParse(m.Groups[1].Value, out h) && uint.TryParse(m.Groups[2].Value, out p) ? Tuple.Create((IntPtr)h, p) : null; }).Where(t => t != null).ToList(); }
    static void Keep() { string now = string.Join(" ", all.Select(f => { uint p; Native.GetWindowThreadProcessId(f.Target, out p); return f.Target.ToInt64() + ":" + p; })); if (Settings.Get(Had, "") != now) Settings.Set(Had, now); }

    // from a shortcut: the window you are in; from a panel: the one you were in before
    public static void Here() { var open = DockBar.OpenWindows(); var h = Native.GetForegroundWindow(); if (!open.ContainsKey(h)) h = DropPanel.Before; if (open.ContainsKey(h)) Turn(h); else Osd.Show("\uE783", "Click into the window first", -1); }
    public static void Turn(IntPtr h)
    {
        var f = all.FirstOrDefault(x => x.Target == h); if (f != null) { Off(f, true); return; } if (h == IntPtr.Zero || !IsWindow(h)) return; if (Native.IsIconic(h)) Native.Restore(h);
        if (!Set(h, true)) { Osd.Show("\uE783", "Windows doesn't allow that for this window", -1); return; } all.Add(new PinFrame(h, x => Off(x, true), x => Off(x, false))); Keep(); Osd.Show("\uE840", "On top: " + Short(Title(h)), -1);
    }
    static void Off(PinFrame f, bool say) { if (!all.Remove(f)) return; if (IsWindow(f.Target)) { Set(f.Target, false); if (say) Osd.Show("\uE77A", "No longer on top", -1); } f.Leave(); Keep(); }
    public static bool On(IntPtr h) { return all.Any(f => f.Target == h); }
    public static IEnumerable<Orders.Order> Say(string q)
    {
        var m = Regex.Match(q, "^(?:always on top|on top|pin window|pin this window|keep on top|stay on top|unpin)(?: (.+))?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; string w = m.Groups[1].Value.Trim();
        foreach (var f in all) { var g = f; yield return new Orders.Order { Glyph = "\uE77A", Text = "Let go of " + Short(Title(g.Target)), Kind = "On top now", Act = () => Off(g, true) }; } if (w == "off" || q.StartsWith("unpin", StringComparison.OrdinalIgnoreCase)) yield break;
        var open = DockBar.OpenWindows(); IntPtr h = w.Length == 0 ? DropPanel.Before : Tiny.Pick(open, Title, w); if (!open.ContainsKey(h) || On(h)) yield break; yield return new Orders.Order { Glyph = "\uE840", Text = "Keep on top: " + Short(Title(h)), Kind = "Above all windows", Act = () => Turn(h) };
    }
}

// the line of light: a window of its own that lets every click through, and a small one for the pin
class PinFrame : Window
{
    const double Room = 12; public readonly IntPtr Target; readonly Shield.WinEventProc proc; IntPtr hook; readonly Line line; readonly Window knob; readonly Action<PinFrame> closed; bool leaving; double w, h;
    public PinFrame(IntPtr target, Action<PinFrame> off, Action<PinFrame> closed)
    {
        Target = target; this.closed = closed; UI.Overlay(this, true); IsHitTestVisible = false; Title = "On top"; Content = line = new Line(); SourceInitialized += (s, e) => Native.MakeClickThrough(new WindowInteropHelper(this).Handle);
        var head = new Head(); knob = new Window { Title = "Pin", Width = 34, Height = 34, Content = head, Cursor = Cursors.Hand, ToolTip = "On top of all windows. Click to let it go." }; UI.Overlay(knob, true); knob.MouseLeftButtonUp += (s, e) => off(this);
        proc = (hh, ev, win, obj, child, th, t) => { if (win != Target || obj != 0) return; if (ev == 0x800B) Place(); else if (ev == 0x8001) closed(this); else if (ev == 0x8002 || ev == 0x8003) Place(); };   // moved; closed; shown or hidden
        uint pid, tid = Native.GetWindowThreadProcessId(target, out pid); hook = Shield.SetWinEventHook(0x8001, 0x800B, IntPtr.Zero, proc, pid, tid, 0); Closed += (s, e) => { if (hook != IntPtr.Zero) Shield.UnhookWinEvent(hook); hook = IntPtr.Zero; knob.Close(); };
        new WindowInteropHelper(this).EnsureHandle(); Place(); line.Go();
    }
    void Place()
    {
        if (leaving) return; int cloaked; var r = Shield.Seen(Target); bool see = Native.IsWindowVisible(Target) && !Native.IsIconic(Target) && !(Native.DwmGetWindowAttribute(Target, 14, out cloaked, 4) == 0 && cloaked != 0) && r.Width > 40, all_ = r.Width >= Scr.Px.Width && r.Height >= Scr.Px.Height; if (!see || all_) { if (IsVisible) { Hide(); knob.Hide(); } return; }
        double k = Scr.K; Left = r.X / k - Room; Top = r.Y / k - Room; if (Math.Abs(w - r.Width / k) > .3 || Math.Abs(h - r.Height / k) > .3) { w = r.Width / k; h = r.Height / k; Width = w + 2 * Room; Height = h + 2 * Room; line.Fit(w, h, Native.IsZoomed(Target)); }
        knob.Left = Math.Max(Scr.L, r.X / k - 17); knob.Top = Math.Max(Scr.T, r.Y / k - 17); if (!IsVisible) { Show(); knob.Show(); }
    }
    public void Leave() { if (leaving) return; leaving = true; knob.Hide(); if (!Motions.Any || !IsVisible) { Close(); return; } line.Away(Close); }

    // it runs round the window once from the pin, then lies still
    class Line : FrameworkElement
    {
        double w, h, t = 9, gone = -1; bool flat; readonly SpringRun run; Action after; public Line() { run = new SpringRun(Step); Unloaded += (s, e) => run.Stop(); }
        public void Fit(double w, double h, bool flat) { this.w = w; this.h = h; this.flat = flat; InvalidateVisual(); } public void Go() { if (Motions.Any) { t = 0; run.Go(); } InvalidateVisual(); } public void Away(Action then) { after = then; gone = 0; run.Go(); }
        bool Step(double dt) { t += dt; InvalidateVisual(); if (gone >= 0) { gone += dt / .3; if (gone < 1) return true; var a = after; after = null; if (a != null) Dispatcher.BeginInvoke(a); return false; } return t < 1.5; }
        protected override void OnRender(DrawingContext g)
        {
            if (w < 40) return; double part = t > 1.5 ? 1 : 1 - Math.Pow(1 - Math.Min(1, t / .8), 3), glow = t > 1.5 ? .5 : .5 + .5 * Math.Exp(-Math.Max(0, t - .75) * 5) * (t > .7 ? 1 : 0), o = gone >= 0 ? 1 - Math.Min(1, gone) : 1, inset = flat ? 2.5 : -1.5, r = flat ? 0 : 9; var c = Theme.Accent; if (Math.Max(c.R, Math.Max(c.G, c.B)) < 90) c = Color.FromRgb(0x6F, 0xB8, 0xFF);
            var box = new Rect(Room + inset, Room + inset, w - 2 * inset, h - 2 * inset); double round = 2 * (box.Width + box.Height); var shape = new RectangleGeometry(box, r, r); Func<double, double, Pen> pen = (a, wide) => { var p = new Pen(Mat.S(Color.FromArgb((byte)(255 * a * o), c.R, c.G, c.B)), wide); if (part < 1) p.DashStyle = new DashStyle(new[] { round * part / wide, round * 2 / wide }, 0); return p; };
            g.DrawGeometry(null, pen(.10 + .16 * glow, 9), shape); g.DrawGeometry(null, pen(.18 + .2 * glow, 5), shape); g.DrawGeometry(null, pen(.95, 2), shape);
        }
    }
    // the pin itself: drops onto the corner and sinks in
    class Head : FrameworkElement
    {
        double y = -13, v, over, to; readonly SpringRun run; public Head() { run = new SpringRun(dt => { Notch.Step(ref y, ref v, 0, dt, 330, 15); over += (to - over) * Math.Min(1, dt * 14); InvalidateVisual(); return Math.Abs(y) + Math.Abs(v) * .05 > .05 || Math.Abs(to - over) > .01; }); Loaded += (s, e) => { if (Motions.Any) run.Go(); else { y = 0; InvalidateVisual(); } }; Unloaded += (s, e) => run.Stop(); MouseEnter += (s, e) => { to = 1; run.Go(); }; MouseLeave += (s, e) => { to = 0; run.Go(); }; }
        protected override void OnRender(DrawingContext g)
        {
            var c = Theme.Accent; if (Math.Max(c.R, Math.Max(c.G, c.B)) < 90) c = Color.FromRgb(0x6F, 0xB8, 0xFF); bool pale = c.R * .3 + c.G * .59 + c.B * .11 > 165; var m = new Point(17, 17 + Math.Min(0, y)); double r = 10.5 + 1.5 * over; for (int i = 3; i > 0; i--) g.DrawEllipse(UI.B(0x18000000), null, new Point(m.X, 18.5), r + i * 1.3, r + i * 1.3);
            g.DrawEllipse(new RadialGradientBrush(Mat.Mix(c, Colors.White, .35), c) { GradientOrigin = new Point(.35, .25) }, new Pen(UI.B(0x90FFFFFF), 1), m, r, r); var t = new FormattedText(over > .5 ? "\uE77A" : "\uE718", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 11, pale ? UI.B(0xE0101218) : Brushes.White, 1.25); g.DrawText(t, new Point(m.X - t.Width / 2, m.Y - t.Height / 2));
        }
    }
}
