using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Five wild seconds: Germu gallops along the top of the dock from one side of the screen to the other, and hops now and then. Click her and she leaps for joy.
// By herself now and then while she may be out, and when a focus round is done; any time with "zoomies". Never in full screen.
class Zoomies : Window
{
    const double W = 150, H = 132, Foot = 14; static Zoomies now; static readonly Random dice = new Random(); static DispatcherTimer clock; static bool worked;
    readonly bool right; readonly double from, to, ground; double x, y, vy, t, run, lift, joy, hop; readonly SpringRun go; readonly View view;
    // how fast she is on her way: she starts and ends at a trot
    internal static double Speed(double part) { double e = Math.Min(1, Math.Min(part, 1 - part) / .16); return 210 + 330 * Math.Max(0, e); }
    public static void Start()
    {
        FocusTimer.Changed += () => { bool w = FocusTimer.InRound; if (worked && !w && FocusTimer.OnBreak && Outside.On) Come(); worked = w; }; clock = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) }; clock.Tick += (s, e) => { if (Outside.On && Settings.Enabled && dice.Next(75) == 0 && Native.IdleSeconds() < 120) Come(); }; clock.Start();
    }
    public static bool Come()
    {
        if (now != null || App.Shooting || !Motions.Full || Native.ForegroundIsFullscreen()) return false; double foot = Scr.T + Scr.H; try { var d = DockBar.Seen(); if (!d.IsEmpty && d.Top > Scr.T + Scr.H * .5 && d.Top < foot) foot = d.Top; } catch (Exception e) { App.Log("zoomies: " + e.Message); } now = new Zoomies(foot, dice.Next(2) == 0); now.Show(); return true;
    }
    Zoomies(double foot, bool right)
    {
        this.right = right; ground = foot; from = Scr.L - W; to = Scr.L + Scr.W; x = right ? from : to; hop = .5 + dice.NextDouble(); UI.Overlay(this, true); Title = "Germu runs by"; Width = W; Height = H; Left = x; Top = ground - H + Foot; Cursor = Cursors.Hand; Content = view = new View(this);
        go = new SpringRun(Step); Loaded += (s, e) => go.Go(); Closed += (s, e) => { go.Stop(); now = null; }; MouseLeftButtonDown += (s, e) => { e.Handled = true; joy = 1.6; if (y <= 0) vy = 430; }; MouseRightButtonUp += (s, e) => Close();
    }
    bool Step(double dt)
    {
        dt = Math.Min(.04, dt); t += dt; joy = Math.Max(0, joy - dt); double part = (x - from) / (to - from), v = Speed(part) * (joy > 0 ? .45 : 1); x += (right ? 1 : -1) * v * dt; run += v * dt / 17; if (y <= 0 && (hop -= dt) < 0) { hop = 1 + 1.4 * dice.NextDouble(); vy = 330 + 90 * dice.NextDouble(); }
        if (vy != 0 || y > 0) { vy -= 1150 * dt; y += vy * dt; if (y <= 0) { y = 0; vy = 0; } } lift += ((y > 1 ? 1 : 0) - lift) * Math.Min(1, dt * 16); Left = x; view.InvalidateVisual(); if (right ? x < to : x > from) return true; Dispatcher.BeginInvoke(new Action(Close)); return false;
    }
    class View : FrameworkElement
    {
        readonly Zoomies z; public View(Zoomies z) { this.z = z; }
        protected override void OnRender(DrawingContext g)
        {
            g.DrawEllipse(UI.B(0x44000000), null, new Point(W / 2, H - Foot + 1), 36 * Math.Max(.4, 1 - z.y / 140), 4.5); g.PushTransform(new ScaleTransform(z.right ? 1 : -1, 1, W / 2, 0)); g.PushTransform(new TranslateTransform(W / 2 - 20, H - Foot - z.y)); g.PushTransform(new RotateTransform(z.y > 1 ? Math.Max(-16, Math.Min(15, -z.vy * .03)) : 0, 18, -24)); RunDog.Draw(g, z.run, z.lift, Math.Max(-1, Math.Min(1, z.vy / 330)), true, false, z.joy > 0, z.t); g.Pop(); g.Pop(); g.Pop();
        }
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(zoomies|germu,? run|run germu|dog run)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F415, Text = "Five wild seconds", Kind = "Germu runs along your dock", Act = () => Come() }; }
}
