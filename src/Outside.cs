using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using D = System.Drawing;

// Germu comes out of the notch now and then: she peeks over the window you are in, or in from an edge of the screen, watches the cursor and goes again. Click her and she is happy. Never in full screen, and only what she covers herself takes a click.
class Outside : Window
{
    const double Wide = 116, Head = 96; internal enum Edge { Window, Bottom, Left, Right }
    static Outside her; static DispatcherTimer clock; static DateTime next = DateTime.MaxValue; static int pets; static readonly Random dice = new Random();
    public static bool On { get { return Settings.Bool("pet.on", false); } }
    public static void Start() { Settings.Changed += Set_; Set_(); }
    static void Set_()
    {
        if (!On || !Settings.Enabled) { if (clock != null) clock.Stop(); next = DateTime.MaxValue; if (her != null) her.Hide_(); return; } if (clock == null) { clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; clock.Tick += (s, e) => { if (DateTime.Now >= next) Come(null); }; } if (clock.IsEnabled) return; next = DateTime.Now.AddSeconds(3); clock.Start();
    }
    static void Later(double seconds) { next = DateTime.Now.AddSeconds(seconds); }

    // where she comes up: the middle of the edge she is behind, and how far she is turned
    internal struct Spot { public double X, Y, Turn; public IntPtr Over; }
    internal static bool Room(D.Rectangle w, D.Rectangle screen, double k) { return w.Width > 300 * k && w.Top - screen.Top > (Head + 14) * k && w.Top < screen.Bottom - 120 * k && w.Left < screen.Right - 200 * k && w.Right > screen.Left + 200 * k; }
    internal static Spot Place(Edge e, D.Rectangle w, D.Rectangle screen, double k, double part)
    {
        double l = screen.Left / k, t = screen.Top / k, r = screen.Right / k, b = screen.Bottom / k; if (e == Edge.Window) { double a = Math.Max(w.Left, screen.Left) / k + Wide * .7, z = Math.Min(w.Right, screen.Right) / k - Wide * 1.9; return new Spot { X = a + Math.Max(0, z - a) * part, Y = w.Top / k }; }   // not over the buttons at the right end
        if (e == Edge.Bottom) return new Spot { X = part < .5 ? l + Wide * (.7 + part * 2) : r - Wide * (.7 + (1 - part) * 2), Y = b }; return new Spot { X = e == Edge.Left ? l : r, Y = t + (b - t) * (.25 + .45 * part), Turn = e == Edge.Left ? 90 : -90 };
    }
    internal static void Come(Edge? ask)
    {
        if (her != null) return; if (Native.ForegroundIsFullscreen() || Tour.On || App.Shooting || Untouched.Now() && ask == null) { Later(20); return; } IntPtr fg = Native.GetForegroundWindow(); var w = Shield.Seen(fg); bool room = Native.ForegroundIsApp() && !Native.IsZoomed(fg) && Room(w, Scr.Px, Scr.K);
        var e = ask ?? (room && dice.Next(3) > 0 ? Edge.Window : (Edge)(1 + dice.Next(3))); if (e == Edge.Window && !room) e = Edge.Bottom; var spot = Place(e, w, Scr.Px, Scr.K, dice.NextDouble()); if (e == Edge.Window) spot.Over = fg; her = new Outside(spot); her.Closed += (s, x) => { her = null; Later(Mascot.Night(DateTime.Now) ? 50 + dice.Next(70) : 25 + dice.Next(50)); }; her.Show();
    }

    readonly Pup pup = new Pup { Width = Wide, Height = Head, Solid = true }; readonly TranslateTransform rise = new TranslateTransform(0, Head + 12); readonly SpringRun run; readonly DispatcherTimer eyes = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; readonly Spot at; D.Rectangle seen; double y = Head + 12, vy, to; DateTime till, glad = DateTime.MinValue, wink; Mood mood; bool going;
    Outside(Spot at)
    {
        this.at = at; UI.Overlay(this, true); Title = "Germu"; Width = Height = Wide + 24; if (at.Over != IntPtr.Zero) seen = Shield.Seen(at.Over);
        // she stands on the lower side of a square; for the sides of the screen the whole square is turned
        var hit = new System.Windows.Shapes.Ellipse { Width = Wide * .74, Height = Head * .9, Fill = Mat.S(Color.FromArgb(1, 0, 0, 0)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Cursor = Cursors.Hand }; var body = new Grid { Width = Wide, Height = Head, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, -9), RenderTransform = rise, Children = { pup, hit } }; Content = new Grid { Background = null, Children = { body }, ClipToBounds = true, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(at.Turn) };
        double half = Width / 2; Left = at.Turn == 0 ? at.X - half : at.Turn > 0 ? at.X : at.X - Width; Top = at.Turn == 0 ? at.Y - Height : at.Y - half;
        run = new SpringRun(Move); int stay = Mascot.Night(DateTime.Now) ? 16 : 9; till = DateTime.Now.AddSeconds(stay + dice.Next(8)); mood = DateTime.Now.Hour >= 23 || DateTime.Now.Hour < 6 ? Mood.Sleep : dice.Next(4) == 0 ? Mood.Tilt : Mood.Idle; wink = DateTime.Now.AddSeconds(1.6);
        hit.MouseLeftButtonDown += (s, e) => { e.Handled = true; if (going) return; pets++; glad = DateTime.Now.AddSeconds(3); till = DateTime.Now.AddSeconds(6); vy -= 260; run.Go(); Watch(); }; hit.MouseRightButtonUp += (s, e) => { e.Handled = true; var p = System.Windows.Forms.Control.MousePosition; new PopMenu(p.X / Scr.K, p.Y / Scr.K).Header("Germu").Item("\uE8FB", "See you later", () => { Hide_(); Dispatcher.BeginInvoke(new Action(() => Later(3600)), DispatcherPriority.ApplicationIdle); }).Item("\uE711", "Stay in the notch", () => Settings.Set("pet.on", false)).Show(); };
        eyes.Tick += (s, e) => Watch(); Loaded += (s, e) => { Watch(); eyes.Start(); run.Go(); }; Closed += (s, e) => { eyes.Stop(); run.Stop(); };
    }
    bool Move(double dt) { for (int i = 0; i < 4; i++) { double d = Math.Min(.03, dt) / 4; vy += ((to - y) * 120 - vy * Motions.Brake(120, going ? 22 : 12)) * d; y += vy * d; } rise.Y = Math.Max(-7, y); if (Math.Abs(to - y) < .2 && Math.Abs(vy) < 2) { y = to; vy = 0; if (going) Close(); return false; } return true; }
    public void Hide_() { if (going) return; going = true; to = Head + 12; if (!Motions.Any) { Close(); return; } run.Go(); }
    void Watch()
    {
        var now = DateTime.Now; if (at.Over != IntPtr.Zero && (!Native.IsWindowVisible(at.Over) || Native.IsIconic(at.Over) || Shield.Seen(at.Over) != seen || Native.GetForegroundWindow() != at.Over && !Mine())) { Hide_(); return; } if (now > till || Native.ForegroundIsFullscreen()) { Hide_(); return; }
        var c = System.Windows.Forms.Control.MousePosition; double dx = c.X / Scr.K - at.X, dy = c.Y / Scr.K - at.Y, side = at.Turn == 0 ? dx : at.Turn > 0 ? dy : -dy; int look = (int)Math.Max(-2, Math.Min(2, Math.Round(side / 170))); var m = now < glad ? Mood.Love : mood; bool near = Math.Abs(dx) < 80 && Math.Abs(dy) < 110;
        if (m == Mood.Idle && near) m = Mood.Happy; else if (m == Mood.Idle && now > wink) { m = Mood.Blink; if (now > wink.AddMilliseconds(180)) wink = now.AddSeconds(1.8 + dice.NextDouble() * 3); } pup.Show(m, look, Mascot.On.Black);
    }
    static bool Mine() { uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid); return pid == (uint)System.Diagnostics.Process.GetCurrentProcess().Id; }

    public static IEnumerable<Orders.Order> Say(string q) { if (!Regex.IsMatch(q, "^(germu( (come )?out| outside)?|desktop pet|pet)$", RegexOptions.IgnoreCase)) yield break; if (On) yield return new Orders.Order { Glyph = "\uE76E", Text = "Call Germu", Kind = "She peeks over your window", Act = () => Come(Edge.Window) }; yield return new Orders.Order { Glyph = "\uE76E", Text = On ? "Germu, stay in the notch" : "Let Germu out of the notch", Kind = "She peeks over windows and edges now and then", Act = () => Settings.Set("pet.on", !On) }; }
}
