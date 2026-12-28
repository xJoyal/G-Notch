using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

// A soft bright frame round the screen that lights your face on a call. By itself while an app uses the camera, or when you say so. Clicks go through it, it steps aside where the cursor is, and others don't see it when you share the screen.
class EdgeLight : Window
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    public static int Mode { get { return (int)Settings.Num("edge.mode", 0, 0, 2); } }   // 0 off, 1 with the camera, 2 on
    public static double Warm { get { return Settings.Num("edge.warm", .45, 0, 1); } } public static double Bright { get { return Settings.Num("edge.bright", .92, .15, 1); } } public static double Thick { get { return Settings.Num("edge.thick", .45, 0, 1); } }
    static EdgeLight open; static DispatcherTimer look; static bool peek;
    public static void Start() { Settings.Changed += Set_; Set_(); }
    public static void Peek(bool on) { peek = on; Set_(); }   // while its panel is open you see it
    internal static void Set_()
    {
        int m = Settings.Enabled && !App.Shooting ? Mode : 0; if (m == 1 && look == null) { look = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; look.Tick += (s, e) => { Privacy.Refresh(); Show_(); }; } if (look != null) look.IsEnabled = m == 1; Show_(); if (open != null) open.light.InvalidateVisual();
    }
    internal static bool Lit(int mode, bool camera, bool panel) { return mode == 2 || mode == 1 && camera || panel && mode > 0; }
    static void Show_() { bool on = Settings.Enabled && !App.Shooting && Lit(Mode, Privacy.Camera, peek); if (on && open == null) { open = new EdgeLight(); open.Closed += (s, e) => open = null; open.Show(); foreach (var w in Application.Current.Windows.OfType<Window>().Where(w => w is Notch || w is Dock || w is DropPanel).ToList()) if (w.Topmost) { w.Topmost = false; w.Topmost = true; } } else if (!on && open != null) open.Out(); }   // under the notch, the dock and its own panel

    // from candle to daylight
    internal static Color Tone(double warm) { Color cold = Color.FromRgb(0xDC, 0xEA, 0xFF), day = Color.FromRgb(0xFF, 0xF6, 0xEA), fire = Color.FromRgb(0xFF, 0xBE, 0x78); double k = warm < .4 ? warm / .4 : (warm - .4) / .6; Color a = warm < .4 ? cold : day, b = warm < .4 ? day : fire; return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
    internal static double Width_(double thick) { return 26 + 110 * thick; }

    readonly Light light = new Light(); readonly DispatcherTimer hand = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) }; bool going;
    EdgeLight()
    {
        UI.Overlay(this, true); Title = "Edge light"; Left = Scr.L; Top = Scr.T; Width = Scr.W; Height = Scr.H; IsHitTestVisible = false; Content = light; Opacity = 0; SourceInitialized += (s, e) => { var h = new WindowInteropHelper(this).Handle; Native.MakeClickThrough(h); if (!App.Tracing) SetWindowDisplayAffinity(h, 0x11); }; Loaded += (s, e) => { UI.Animate(this, OpacityProperty, 1, 420); hand.Start(); }; Closed += (s, e) => hand.Stop();
        hand.Tick += (s, e) => { var p = System.Windows.Forms.Control.MousePosition; var at = new Point(p.X / Scr.K - Left, p.Y / Scr.K - Top); double w = Width_(Thick) + 60; bool near = at.X >= -5 && at.X <= Width + 5 && at.Y >= -5 && at.Y <= Height + 5 && (at.X < w || at.Y < w || at.X > Width - w || at.Y > Height - w); var to = near ? (Point?)at : null; if (to == light.Hand || to.HasValue && light.Hand.HasValue && (to.Value - light.Hand.Value).Length < 3) return; light.Hand = to; light.InvalidateVisual(); };
    }
    void Out() { if (going) return; going = true; var a = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(Motions.Any ? 300 : 0)); a.Completed += (s, e) => Close(); BeginAnimation(OpacityProperty, a); }
    class Light : FrameworkElement
    {
        public Point? Hand;
        protected override void OnRender(DrawingContext g)
        {
            double w = ActualWidth, h = ActualHeight, t = Width_(Thick), b = Bright; if (w < 300) return; var c = Tone(Warm); var all = new Rect(0, 0, w, h); if (Hand.HasValue) g.PushClip(Geometry.Combine(new RectangleGeometry(all), new EllipseGeometry(Hand.Value, 86, 86), GeometryCombineMode.Exclude, null));
            var inner = new Rect(t, t, w - 2 * t, h - 2 * t); g.DrawGeometry(Mat.S(Color.FromArgb((byte)(255 * b), c.R, c.G, c.B)), null, Geometry.Combine(new RectangleGeometry(all), new RectangleGeometry(inner, 34, 34), GeometryCombineMode.Exclude, null));
            for (int i = 0; i < 14; i++) { double k = (i + .5) / 14, d = i * 2.6 + 1.3; g.DrawRoundedRectangle(null, new Pen(Mat.S(Color.FromArgb((byte)(255 * b * Math.Pow(1 - k, 2.2)), c.R, c.G, c.B)), 2.9), new Rect(inner.X + d, inner.Y + d, inner.Width - 2 * d, inner.Height - 2 * d), Math.Max(1, 34 - d), Math.Max(1, 34 - d)); } if (Hand.HasValue) g.Pop();
        }
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (!Regex.IsMatch(q, "^(edge light|ring light|face light|video light)( (on|off))?$", RegexOptions.IgnoreCase)) yield break; yield return new Orders.Order { Glyph = "\uE793", Text = Mode == 2 ? "Edge light off" : "Edge light on", Kind = "The screen's edge lights your face", Act = () => Settings.Set("edge.mode", Mode == 2 ? 0 : 2) }; yield return new Orders.Order { Glyph = "\uE713", Text = "Edge light\u2026", Kind = "Warmth, width, with the camera", Act = () => App.Open(new EdgeLightPanel()) }; }
}

class EdgeLightPanel : DropPanel
{
    readonly WrapPanel ways = new WrapPanel { Margin = new Thickness(0, 12, 0, 6) }; readonly TextBlock says = UI.Text("", 12, UI.Grey, FontWeights.Normal);
    public EdgeLightPanel() : base(380)
    {
        Title = "Edge light"; Body.Children.Add(Kit.Title(Title)); foreach (string x in new[] { "Off", "With the camera", "On" }) { int n = ways.Children.Count; ways.Children.Add(Kit.Pill(x, () => { Settings.Set("edge.mode", n); Fill(); })); } Body.Children.Add(ways);
        Action<string, string, string, double> slide = (name, glyph, key, v) => { var h = UI.Text(name, 12, UI.Grey, FontWeights.SemiBold); h.Margin = new Thickness(4, 8, 0, 6); Body.Children.Add(h); var b = new BarSlider(glyph) { Value = v }; System.Windows.Automation.AutomationProperties.SetName(b, name); b.Changed += x => { Settings.Rest(key, Math.Round(x, 2)); EdgeLight.Set_(); }; Body.Children.Add(b); };
        slide("How bright", "\uE706", "edge.bright", EdgeLight.Bright); slide("How warm", "\uE793", "edge.warm", EdgeLight.Warm); slide("How wide", "\uE740", "edge.thick", EdgeLight.Thick); says.TextWrapping = TextWrapping.Wrap; says.Margin = new Thickness(4, 12, 4, 0); Body.Children.Add(says); Loaded += (s, e) => EdgeLight.Peek(true); Closed += (s, e) => EdgeLight.Peek(false); Fill();
    }
    void Fill() { int m = EdgeLight.Mode; for (int i = 0; i < 3; i++) { var b = (Border)ways.Children[i]; b.Background = i == m ? (Brush)UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = i == m ? UI.OnAccent : UI.White; } says.Text = m == 1 ? "Comes on while an app uses the camera, and goes with it. You see it while this is open." : m == 2 ? "It steps aside where the cursor is. Others don't see it when you share your screen." : "Lights your face in video calls. Turn the screen's own brightness up for more."; }
}
