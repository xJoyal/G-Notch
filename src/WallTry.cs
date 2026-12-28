using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

// A circle that loads: a comet runs round it, the arc fills as far as the download is, and it bursts when it is there.
class LoadRing : FrameworkElement
{
    const double Wide = 34; readonly SpringRun run; Func<double> part; bool on; double turn, full, seen, burst = 1, breath; public bool On { get { return on; } }
    public LoadRing() { Height = Wide; Width = 0; IsHitTestVisible = false; VerticalAlignment = VerticalAlignment.Center; run = new SpringRun(Step); Unloaded += (s, e) => { on = false; run.Stop(); }; }
    // part: how much is there, 0 to 1; null when nobody knows
    public void Begin(Func<double> part) { this.part = part; if (!on) full = 0; on = true; burst = 1; run.Go(); }
    public void End(bool good) { if (!on) return; on = false; if (good) { full = 1; burst = 0; } run.Go(); }
    internal void Pose(double at) { on = true; seen = 1; full = at; turn = 200; Width = Wide + 10; InvalidateVisual(); }
    bool Step(double dt)
    {
        turn = (turn + dt * 330) % 360; breath += dt * 2.6; double to = !on ? full : part == null ? .32 + .22 * Math.Sin(breath) : Math.Max(.08, part()); full += (to - full) * Math.Min(1, dt * 7); burst = Math.Min(1, burst + dt / .55);
        double want = on || burst < 1 ? 1 : 0; seen += (want - seen) * Math.Min(1, dt * 11); if (Math.Abs(want - seen) < .01) seen = want; Width = seen * (Wide + 10); InvalidateVisual(); return on || seen > 0 || burst < 1;
    }
    static Point At(double r, double deg) { double a = deg * Math.PI / 180; return new Point(Wide / 2 + r * Math.Sin(a), Wide / 2 - r * Math.Cos(a)); }
    static Pen Line(Color c, double alpha, double wide) { return new Pen(Mat.S(Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, alpha))), c.R, c.G, c.B)), wide) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; }
    protected override void OnRender(DrawingContext g)
    {
        if (seen <= .01) return; const double R = 12; var mid = new Point(Wide / 2, Wide / 2); var c = UI.Accent.Color; g.PushOpacity(Math.Min(1, seen)); double left = burst < 1 ? 1 - burst : 1;
        g.DrawEllipse(null, Line(Colors.White, .16 * left, 2.4), mid, R, R); double sweep = 360 * Math.Max(.02, Math.Min(1, full)); const int N = 30;
        // the arc grows brighter towards its head, with a wide soft light under it
        for (int i = 0; i < N; i++) { double u = (i + 1.0) / N; Point a = At(R, turn - sweep * (1 - (double)i / N)), b = At(R, turn - sweep * (1 - u)); g.DrawLine(Line(c, .20 * u * left, 7), a, b); g.DrawLine(Line(Mat.Mix(c, Colors.White, u * u * .8), (.15 + .85 * u) * left, 2.6), a, b); }
        for (int i = 0; i < 3; i++) { double q = -turn * 1.4 + i * 120; g.DrawLine(Line(c, .75 * left, 1.6), At(6.5, q), At(6.5, q + 34)); }
        var head = At(R, turn); g.DrawEllipse(new RadialGradientBrush(Color.FromArgb((byte)(230 * left), 255, 255, 255), Color.FromArgb(0, c.R, c.G, c.B)), null, head, 5, 5);
        if (burst < 1) { double e = 1 - Math.Pow(1 - burst, 3); g.DrawEllipse(null, Line(c, 1 - e, 2.4 * (1 - e) + .4), mid, R + 4 * e, R + 4 * e); for (int i = 0; i < 8; i++) g.DrawLine(Line(Colors.White, 1 - e, 1.6), At(4 + 9 * e, i * 45), At(6 + 10 * e, i * 45)); }
        g.Pop();
    }
}

// The real desktop with another wallpaper, for a look: nothing is set, only the desktop page is told. If G-Notch stops meanwhile, your own is simply there again.
class WallTry : Window
{
    readonly DispatcherTimer again = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; readonly string file; readonly bool film; bool moved; readonly TaskCompletionSource<bool> gone = new TaskCompletionSource<bool>(); bool busy, over; readonly TextBlock says, useText;
    public Task<bool> Done { get { return gone.Task; } }   // true: it is the wallpaper now
    public static WallTry Now;
    // use: puts it on the desktop for good and tells how far it is; null, or what went wrong
    public WallTry(string file, string title, Func<Action<double>, Task<string>> use)
    {
        this.file = file; film = file.EndsWith(".mp4"); UI.Overlay(this, false); Title = "Wallpaper preview"; SizeToContent = SizeToContent.WidthAndHeight; says = UI.Text(title, 13.5, UI.White, FontWeights.SemiBold); says.MaxWidth = 260; says.TextTrimming = TextTrimming.CharacterEllipsis; says.VerticalAlignment = VerticalAlignment.Center; says.Margin = new Thickness(14, 0, 14, 0);
        var back = Kit.Pill("Back", () => End(false)); back.Margin = new Thickness(0, 0, 6, 0); var take = Kit.Pill("Use this", null); useText = (TextBlock)take.Child; take.Background = UI.Accent; useText.Foreground = UI.OnAccent; take.Margin = new Thickness(0);
        Func<Task> go = async () => { if (busy || over) return; busy = true; useText.Text = "Loading\u2026"; string wrong = await use(p => useText.Text = p >= 1 ? "Checking\u2026" : Math.Round(p * 100) + "%"); busy = false; if (wrong == null) { End(true); return; } useText.Text = "Use this"; says.Text = wrong; }; ((Tap)take).Hands.Press = () => { var t = go(); }; take.MouseLeftButtonUp += (s, e) => { var t = go(); };
        Content = new Border { Background = UI.Panel, CornerRadius = new CornerRadius(22), Padding = new Thickness(8), Margin = new Thickness(12), BorderBrush = Mat.S(Color.FromArgb(0x3C, 255, 255, 255)), BorderThickness = new Thickness(1), Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { says, back, take } } };
        SizeChanged += (s, e) => { var a = App.Free; Left = a.Right / Scr.K - ActualWidth - 14; Top = a.Bottom / Scr.K - ActualHeight - 14; }; KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; End(false); } }; Closed += (s, e) => End(false);
    }
    public void Begin()
    {
        moved = WinTools.Loose().Count > 0; if (moved) WinTools.Desktop(); Now = this; Desk.Trying = true; again.Tick += (s, e) => Say(); again.Start(); Say(); Show(); Activate();   // again and again: the page may just be starting, having napped behind your windows
    }
    void Say() { Desk.Page("window.germuTry&&germuTry({" + (film ? "video" : "photo") + ":'" + file + "'})"); }
    async void End(bool used)
    {
        if (over || busy) return; over = true; again.Stop(); if (used) await Task.Delay(900);   // the page has its new one by then
        Desk.Page("window.germuTry&&germuTry(null)"); await Task.Delay(500); Desk.Trying = false; Desk.Stale(); if (moved && WinTools.Loose().Count == 0) WinTools.Desktop();   // you opened something meanwhile: then Windows would only hide that
        Now = null; await Task.Delay(350); if (IsLoaded) Close(); Clear(); gone.TrySetResult(used);
    }
    internal static void Clear() { try { foreach (var f in Directory.GetFiles(Wallpaper.Live, "try-*")) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
}
