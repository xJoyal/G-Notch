using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// A message kept for later: flick its card to the left or the right and it leaves the notch as a drop, hanging beside it as a glass bubble.
// A click brings the card back, a right-click bursts the bubble. Up to three on each side; while the notch is open they slip behind it.
class Bubble : Window
{
    const double D = 34, W = 64; internal const int Most = 3; static readonly List<Bubble> all = new List<Bubble>(); static readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; static bool wired;
    readonly Notify.Item item; readonly int side; readonly Face face; readonly SpringRun run; double x, v, y, goal = double.NaN; bool away, leaving;
    public static int Count { get { return all.Count; } }

    // the middle of the n-th bubble beside a notch from l to r
    internal static double Place(double l, double r, int side, int n, double also) { double off = 9 + also + D / 2 + n * (D + 8); return side < 0 ? l - off : r + off; }
    public static void Keep(Notify.Item it, ImageSource icon, string glyph, int side)
    {
        if (!wired) { wired = true; watch.Tick += (s, e) => Follow(); } var same = all.Where(b => b.side == side && !b.leaving).ToList(); if (same.Count >= Most) same[0].Burst(); var n = new Bubble(it, icon, glyph, side); all.Add(n); Follow(); n.Show(); watch.Start();
    }
    Bubble(Notify.Item it, ImageSource icon, string glyph, int side)
    {
        item = it; this.side = side; UI.Overlay(this, true); Width = W; Height = W; Cursor = Cursors.Hand; ToolTip = it.Title + (it.Body.Length > 0 ? "\n" + it.Body : "") + "\nClick: show it again. Right-click: away with it."; Content = face = new Face(icon, glyph); run = new SpringRun(Step);
        MouseLeftButtonUp += (s, e) => { if (leaving) return; leaving = true; Gone(); Notch.Again(item); }; MouseRightButtonUp += (s, e) => { e.Handled = true; Burst(); }; MouseEnter += (s, e) => { face.Over = 1; face.Go(); }; MouseLeave += (s, e) => { face.Over = 0; face.Go(); };
    }
    void Gone() { all.Remove(this); if (all.Count == 0) watch.Stop(); run.Stop(); face.Stop(); Close(); Follow(); }
    void Burst() { if (leaving) return; leaving = true; IsHitTestVisible = false; face.Burst(Gone); }
    static void Follow()
    {
        Rect r; double round; bool floats; bool on = Notch.Shape(out r, out round, out floats) && !Notch.Open_ && r.Height < 70; foreach (int side in new[] { -1, 1 })
        {
            int n = 0; foreach (var b in all.Where(q => q.side == side && !q.leaving)) { if (b.away == on) { b.away = !on; b.IsHitTestVisible = on; b.face.Shown = on ? 1 : 0; b.face.Go(); } if (r.IsEmpty) continue; double to = on ? Place(r.Left, r.Right, side, n, side > 0 ? Notch.Beside : 0) : side < 0 ? r.Left + 30 : r.Right - 30; if (double.IsNaN(b.goal)) { b.x = side < 0 ? r.Left + 20 : r.Right - 20; b.v = side * 260; } if (on) b.y = r.Top + Math.Min(r.Height, 40) / 2; b.goal = to; b.Put(); if (Math.Abs(b.x - to) > .3) b.run.Go(); n++; }
        }
    }
    void Put() { Left = x - W / 2; Top = y - W / 2; }
    internal static bool Spring(ref double x, ref double v, double goal, double dt) { Notch.Step(ref x, ref v, goal, dt, 170, 13); if (Math.Abs(x - goal) > .25 || Math.Abs(v) > 3) return true; x = goal; v = 0; return false; }
    bool Step(double dt) { bool go = Spring(ref x, ref v, goal, Math.Min(.05, dt)); face.Pull = Math.Max(-.28, Math.Min(.28, v / 1500)); face.InvalidateVisual(); Put(); return go; }

    // glass with the app's icon in it: stretched while it flies, a slow gleam when the cursor comes, a ring of droplets when it bursts
    class Face : FrameworkElement
    {
        readonly ImageSource icon; readonly string glyph; public double Pull, Over, Shown = 1; double over, seen = .01, vs, gone = -1, gleam; readonly SpringRun run; Action after;
        public Face(ImageSource icon, string glyph) { this.icon = icon; this.glyph = glyph; run = new SpringRun(Step); Loaded += (s, e) => run.Go(); }
        public void Go() { run.Go(); } public void Stop() { run.Stop(); } public void Burst(Action then) { after = then; gone = 0; run.Go(); }
        bool Step(double dt)
        {
            dt = Math.Min(.05, dt); InvalidateVisual(); if (gone >= 0) { gone += dt / .34; if (gone < 1) return true; var a = after; after = null; if (a != null) Dispatcher.BeginInvoke(a); return false; }
            Notch.Step(ref seen, ref vs, Shown, dt, 260, 16); over += (Over - over) * Math.Min(1, dt * 12); if (Over > 0 && gleam < 1) gleam += dt / .7; else if (Over == 0) gleam = 0; return Math.Abs(seen - Shown) + Math.Abs(vs) * .02 > .004 || Math.Abs(Over - over) > .01 || Over > 0 && gleam < 1;
        }
        protected override void OnRender(DrawingContext g)
        {
            var m = new Point(W / 2, W / 2); double r = D / 2; var acc = Theme.Accent; if (gone >= 0)
            {
                double u = Math.Min(1, gone), o = 1 - u; if (u < .3) g.DrawEllipse(null, new Pen(Mat.S(Color.FromArgb((byte)(200 * (1 - u / .3)), 255, 255, 255)), 1.5), m, r * (1 + u), r * (1 + u)); for (int i = 0; i < 9; i++) { double a = i * .698 + .3, far = r * (.75 + .85 * (1 - o * o)); g.DrawEllipse(Mat.S(Color.FromArgb((byte)(230 * o), i % 3 == 0 ? acc.R : (byte)235, i % 3 == 0 ? acc.G : (byte)240, i % 3 == 0 ? acc.B : (byte)255)), null, new Point(m.X + far * Math.Cos(a), m.Y + far * Math.Sin(a) + 7 * u * u), 2.3 * o + .4, 2.3 * o + .4); } return;
            }
            double k = Math.Max(0, seen) * (1 + .1 * over); if (k < .03) return; g.PushTransform(new ScaleTransform(k * (1 + Math.Abs(Pull)), k * (1 - Math.Abs(Pull) * .7), m.X, m.Y));
            for (int i = 3; i > 0; i--) g.DrawEllipse(UI.B(0x14000000), null, new Point(m.X, m.Y + 2), r + i * 1.6, r + i * 1.6); g.DrawEllipse(Mat.S(Color.FromRgb(0x15, 0x17, 0x1D)), null, m, r, r); g.DrawEllipse(Mat.S(Color.FromArgb((byte)(26 + 34 * over), acc.R, acc.G, acc.B)), null, m, r, r);
            if (icon != null) { g.PushClip(new RectangleGeometry(new Rect(m.X - 10, m.Y - 10, 20, 20), 5, 5)); g.DrawImage(icon, new Rect(m.X - 10, m.Y - 10, 20, 20)); g.Pop(); }
            else { var t = new FormattedText(glyph, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), 15, UI.White, 1.25); g.DrawText(t, new Point(m.X - t.Width / 2, m.Y - t.Height / 2)); }
            var rim = new LinearGradientBrush(Color.FromArgb(190, 255, 255, 255), Color.FromArgb(30, 255, 255, 255), 70); g.DrawEllipse(null, new Pen(rim, 1.1), m, r - .5, r - .5); g.PushClip(new EllipseGeometry(m, r, r)); g.DrawEllipse(UI.B(0x24FFFFFF), null, new Point(m.X - 3, m.Y - r * .82), r * .8, r * .42);
            if (gleam > 0 && gleam < 1) { double gx = m.X - r * 2 + gleam * r * 4; g.PushTransform(new RotateTransform(22, m.X, m.Y)); g.DrawRectangle(UI.B(0x38FFFFFF), null, new Rect(gx - 4, m.Y - r * 1.5, 8, r * 3)); g.Pop(); } g.Pop(); g.Pop();
        }
    }
}

// the flick on the notch
partial class Notch
{
    readonly TranslateTransform flick = new TranslateTransform(); double flickFrom = double.NaN; bool flicked;
    internal static bool Open_ { get { return here != null && here.expanded; } } internal static double Beside { get { return here != null && here.satOn ? 43 : 0; } }
    internal static void Again(Notify.Item it) { var n = here; if (n == null) return; n.notes.Enqueue(it); if (!n.NoteShowing) n.NextNote(false); }
    // how far to flick: a third of the card, at least 46
    internal static int Flicked(double dx, double wide) { return Math.Abs(dx) < Math.Max(46, wide * .2) ? 0 : Math.Sign(dx); }
    void BuildFlick()
    {
        note.RenderTransform = flick; Action rest = () => { flickFrom = double.NaN; flicked = false; if (pill.IsMouseCaptured) pill.ReleaseMouseCapture(); };
        pill.PreviewMouseLeftButtonDown += (s, e) => { flicked = false; flickFrom = NoteShowing && !Caring ? e.GetPosition(this).X : double.NaN; };
        pill.PreviewMouseMove += (s, e) => { if (double.IsNaN(flickFrom)) return; if (e.LeftButton != MouseButtonState.Pressed || !NoteShowing) { rest(); FlickBack(); return; } double dx = e.GetPosition(this).X - flickFrom; if (!flicked && Math.Abs(dx) < 7) return; if (!flicked) { flicked = true; openTimer.Stop(); pill.CaptureMouse(); flick.BeginAnimation(TranslateTransform.XProperty, null); } flick.X = dx * .7; if (noteUntil < DateTime.Now.AddSeconds(2)) noteUntil = DateTime.Now.AddSeconds(2); };
        pill.PreviewMouseLeftButtonUp += (s, e) =>
        {
            if (!flicked) { flickFrom = double.NaN; return; } e.Handled = true; int way = Flicked(e.GetPosition(this).X - flickFrom, pill.ActualWidth); rest(); if (way == 0 || noteShown == null) { FlickBack(); return; }
            var it = noteShown; Bubble.Keep(it, noteIcon.Source, OwnGlyph(it.AppId), way); NextNote(true); flick.X = 0;
        };
        pill.LostMouseCapture += (s, e) => { if (flicked) { rest(); FlickBack(); } };
    }
    void FlickBack() { flick.BeginAnimation(TranslateTransform.XProperty, new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = new System.Windows.Media.Animation.BackEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut, Amplitude = .5 }, FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop }); flick.X = 0; }
}
