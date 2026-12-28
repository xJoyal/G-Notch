using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

// Twelve sounds for the right moment, on a click or the keys 1 to = . All made here from numbers; no recordings.
static class Effects
{
    public const int Rate = 44100; public static readonly string[] Names = { "Ba dum tss", "Drum roll", "Applause", "Sad trombone", "Air horn", "Boing", "Coin", "Laser", "Ding", "Wrong", "Crickets", "Magic" }; public static readonly int[] Looks = { 0x1F941, 0x1FA98, 0x1F44F, 0x1F3BA, 0x1F4E3, 0x1F3C0, 0x1FA99, 0x1F52B, 0x1F514, 0x274C, 0x1F997, 0x2728 };
    static readonly float[][] made = new float[12][];
    public static float[] Get(int n) { var w = made[n]; if (w == null) made[n] = w = Make(n); return w; }
    public static void Cool() { for (int i = 0; i < made.Length; i++) made[i] = null; }
    internal static float[] Make(int n)
    {
        var r = new Random(n + 5); double[] long_ = { 1.9, 3.4, 3.2, 3.1, 1.5, 1.1, .8, .5, 1.8, .8, 2.6, 2.0 }; int len = (int)(Rate * long_[n]); var b = new double[len]; const double T = 2 * Math.PI;
        Action<double, double, double, double, double> drum = (at, hz, loud, ms, bend) => { double p = 0; for (int i = (int)(at * Rate); i < len; i++) { double t = i / (double)Rate - at; if (t * 1000 > ms * 6) break; p += T * hz * (1 + bend * Math.Exp(-t * 38)) / Rate; b[i] += loud * Math.Sin(p) * Math.Exp(-t * 1000 / ms); } };
        Action<double, double, double, double> hiss = (at, loud, ms, soft) => { double a = 0, q = 0; for (int i = (int)(at * Rate); i < len; i++) { double t = i / (double)Rate - at; if (t * 1000 > ms * 6) break; double w = r.NextDouble() * 2 - 1; a += soft * (w - a); q += .08 * (a - q); b[i] += loud * (a - q) * Math.Exp(-t * 1000 / ms); } };
        Action<double, double, double, double> bell = (at, hz, loud, ms) => { foreach (var h in new[] { new[] { 1, 1.0 }, new[] { 2.0, .5 }, new[] { 2.76, .3 }, new[] { 5.4, .15 } }) for (int i = (int)(at * Rate); i < len; i++) { double t = i / (double)Rate - at; b[i] += loud * h[1] * Math.Sin(T * hz * h[0] * t) * Math.Exp(-t * 1000 * (1 + h[0] * .4) / ms) * Math.Min(1, t * 900); } };
        // a horn: many overtones, opened by "wah"
        Action<double, double, double, double, double, double> horn = (at, time, hz, loud, wah, shake) => { double p = 0; for (int i = (int)(at * Rate); i < Math.Min(len, (int)((at + time) * Rate)); i++) { double t = i / (double)Rate - at, env = Math.Min(1, t / .03) * Math.Min(1, (time - t) / .06), open = .35 + .65 * Math.Min(1, t / wah); p += T * hz * (1 + shake * Math.Sin(T * 5.6 * t) * Math.Min(1, t * 2)) / Rate; double v = 0; for (int h = 1; h < 13; h++) v += Math.Sin(p * h) / h * Math.Exp(-h * (1 - open) * .7); b[i] += loud * env * v; } };
        switch (n)
        {
            case 0: drum(0, 190, .9, 90, .8); hiss(0, .3, 30, .7); drum(.19, 130, 1, 120, .8); hiss(.19, .3, 30, .7); hiss(.62, 1.1, 260, .95); bell(.62, 3140, .05, 500); drum(.62, 58, .9, 110, 1.2); break;
            case 1: { double at = 0; while (at < 2.45) { double k = at / 2.45; hiss(at, .25 + .6 * k * k, 24, .75); drum(at, 185, .16 + .3 * k, 30, .3); at += .042 + .012 * r.NextDouble(); } hiss(2.55, 1.5, 230, .95); drum(2.55, 60, 1.3, 130, 1.4); break; }
            case 2: for (int i = 0; i < 620; i++) { double at = 3.0 * r.NextDouble(), env = Math.Min(1, at / .35) * Math.Min(1, (3.1 - at) / 1.3); hiss(at, env * (.18 + .3 * r.NextDouble()), 5 + 7 * r.NextDouble(), .25 + .5 * r.NextDouble()); } break;
            case 3: horn(0, .5, 233.1, .5, .16, .004); horn(.55, .5, 220, .5, .16, .004); horn(1.1, .5, 207.7, .5, .16, .004); horn(1.65, 1.4, 196, .55, .3, .022); break;
            case 4: foreach (double at in new[] { 0, .2, .4 }) foreach (double d in new[] { 1, 1.012, .5 }) horn(at, at == .4 ? 1.0 : .16, 554.4 * d, .4, .01, 0); break;
            case 5: { double p = 0; for (int i = 0; i < len; i++) { double t = i / (double)Rate; p += T * (120 + 260 * t + 70 * Math.Sin(T * 13 * t) * Math.Exp(-t * 2.2)) / Rate; b[i] = (Math.Sin(p) + .4 * Math.Sin(2 * p) + .2 * Math.Sin(3 * p)) * Math.Exp(-t * 3.4) * Math.Min(1, t * 300); } break; }
            case 6: for (int i = 0; i < len; i++) { double t = i / (double)Rate, hz = t < .075 ? 987.8 : 1318.5, s = Math.Sin(T * hz * t); b[i] = (Math.Sign(s) * .35 + s * .5) * (t < .075 ? 1 : Math.Exp(-(t - .075) * 5.5)); } break;
            case 7: { double p = 0; for (int i = 0; i < len; i++) { double t = i / (double)Rate; p += T * (180 + 2600 * Math.Exp(-t * 11)) / Rate; b[i] = (Math.Sin(p) + .3 * Math.Sign(Math.Sin(p))) * Math.Exp(-t * 7); } break; }
            case 8: bell(0, 1046.5, 1, 700); break;
            case 9: horn(0, .3, 116.5, .7, .01, 0); horn(0, .3, 123.5, .6, .01, 0); horn(.36, .42, 98, .7, .01, 0); horn(.36, .42, 104, .6, .01, 0); break;
            case 10: for (int c = 0; c < 5; c++) for (int k = 0; k < 4; k++) { double at = c * .52 + k * .045; for (int i = (int)(at * Rate); i < Math.Min(len, (int)((at + .032) * Rate)); i++) { double t = i / (double)Rate - at; b[i] += .7 * Math.Sin(T * 4480 * t) * Math.Sin(Math.PI * t / .032); } } break;
            default: { int[] up = { 0, 4, 7, 12, 16, 19, 24, 28, 31, 36 }; for (int i = 0; i < up.Length; i++) bell(i * .062, 523.25 * Math.Pow(2, up[i] / 12.0), .5, 420); break; }
        }
        double most = Math.Max(1e-6, b.Max(v => Math.Abs(v))); var f = new float[len]; int fade = Rate / 60; for (int i = 0; i < len; i++) f[i] = (float)(Math.Tanh(b[i] / most * 1.5) / Math.Tanh(1.5) * .85 * Math.Min(1, (len - i) / (double)fade)); return f;
    }
}

class SoundboardPanel : DropPanel
{
    readonly List<Pad> pads = new List<Pad>(); TypeSound.Voice now; static readonly Key[] keys = { Key.D1, Key.D2, Key.D3, Key.D4, Key.D5, Key.D6, Key.D7, Key.D8, Key.D9, Key.D0, Key.OemMinus, Key.OemPlus }; const string Marks = "1234567890-=";
    public SoundboardPanel() : base(520)
    {
        Title = "Soundboard"; var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) }; var hush = Kit.Pill("Hush", () => { if (now != null) now.Off = true; foreach (var p in pads) p.Rest(); }); DockPanel.SetDock(hush, Dock.Right); head.Children.Add(hush); head.Children.Add(Kit.Title(Title)); Body.Children.Add(head); var grid = new UniformGrid { Columns = 4, Margin = new Thickness(-4, 0, -4, 0) }; for (int i = 0; i < Effects.Names.Length; i++) { int n = i; var p = new Pad(Effects.Names[i], Effects.Looks[i], Marks[i].ToString(), () => Play(n)); pads.Add(p); grid.Children.Add(p); } Body.Children.Add(grid);
        var v = new BarSlider("\uE767") { Value = Settings.Num("board.vol", .6, 0, 1), Margin = new Thickness(0, 12, 0, 0) }; System.Windows.Automation.AutomationProperties.SetName(v, "How loud"); v.Changed += x => Settings.Rest("board.vol", Math.Round(x, 2)); Body.Children.Add(v);
        Focusable = true; Loaded += (s, e) => { Focus(); TypeSound.Mute = true; if (!App.Shooting) TypeSound.Ready(); Task.Run(() => { for (int i = 0; i < Effects.Names.Length; i++) Effects.Get(i); }); }; Closed += (s, e) => { TypeSound.Mute = false; Effects.Cool(); }; PreviewKeyDown += (s, e) => { int i = Array.IndexOf(keys, e.Key); if (i < 0 || e.IsRepeat || Keyboard.Modifiers != ModifierKeys.None) return; e.Handled = true; Play(i); };
    }
    void Play(int n) { var w = Effects.Get(n); double v = Settings.Num("board.vol", .6, 0, 1); now = TypeSound.Note(w, 1, v * v * 1.1, .5); pads[n].Hit(w.Length / (double)Effects.Rate); }

    // a pad gives way under the click, and a line runs round it as long as the sound lasts
    class Pad : Border
    {
        readonly ScaleTransform size = new ScaleTransform(1, 1); readonly Ring ring = new Ring(); readonly SpringRun run; double at = 1, v, left, all = 1;
        class Ring : FrameworkElement { public double Part; protected override void OnRender(DrawingContext g) { if (Part <= 0) return; var r = new Rect(1.5, 1.5, ActualWidth - 3, ActualHeight - 3); double round = 2 * (r.Width + r.Height) - 30; var p = new Pen(UI.Accent, 2.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, DashCap = PenLineCap.Round }; p.DashStyle = new DashStyle(new[] { Math.Max(.01, round * Part / 2.6), 4000 }, 0); g.DrawRoundedRectangle(null, p, r, 17, 17); } }
        public Pad(string name, int look, string key, Action hit)
        {
            Margin = new Thickness(4); CornerRadius = new CornerRadius(18); Background = Mat.Down(Theme.Shade(Theme.Accent, -.35, 0x50), Theme.Shade(Theme.Accent, -.6, 0x38)); RenderTransform = size; RenderTransformOrigin = new Point(.5, .5); Cursor = Cursors.Hand; var pic = Emoji.Picture(look, 34); pic.HorizontalAlignment = HorizontalAlignment.Center; var t = UI.Text(name, 12.5, UI.White, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 7, 0, 0); var k = UI.Text(key, 10.5, UI.Grey, FontWeights.SemiBold); k.HorizontalAlignment = HorizontalAlignment.Right; k.VerticalAlignment = VerticalAlignment.Top; k.Margin = new Thickness(0, 7, 10, 0);
            Child = new Grid { Height = 92, Children = { new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { pic, t } }, k, ring } }; System.Windows.Automation.AutomationProperties.SetName(this, name); MouseLeftButtonDown += (s, e) => { e.Handled = true; hit(); }; run = new SpringRun(dt => { v += ((1 - at) * 420 - v * Motions.Brake(420, 15)) * dt; at += v * dt; size.ScaleX = size.ScaleY = at; left = Math.Max(0, left - dt); ring.Part = left / all; ring.InvalidateVisual(); return left > 0 || Math.Abs(1 - at) > .001 || Math.Abs(v) > .01; }); Unloaded += (s, e) => run.Stop();
        }
        public void Hit(double seconds) { at = Math.Min(at, .9); v = -1.2; left = all = seconds; run.Go(); }
        public void Rest() { left = 0; run.Go(); }
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(sound ?board|sound effects|ba ?dum ?tss)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE767", Text = "Soundboard", Kind = "Twelve sounds for the right moment", Act = () => App.Open(new SoundboardPanel()) }; }
}
