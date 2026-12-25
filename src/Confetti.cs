using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

// Paper out of the notch when something is done: a task, a focus round, a habit, the water goal, a big day. It flies, turns over and flutters down; then nothing of it is left.
static class Confetti
{
    internal class Bit { public double X, Y, U, V, A, W, F, G, Age, Life; public int C; }
    static readonly uint[] tones = { 0xFFFF5C7A, 0xFFFFD166, 0xFF4DD0E1, 0xFF7ED957, 0xFFB388FF, 0xFFFF9F43, 0xFFFFFFFF }; static List<Bit> all; static readonly Random r = new Random();
    public static bool On { get { return Settings.Bool("confetti.on", true); } }
    public static void Start() { Treats.Given += n => { if (On) App.UI.BeginInvoke(new Action(() => Throw(70))); }; }
    internal static List<Bit> Load(Rect from, int n, Random r) { return Enumerable.Range(0, n).Select(i => { bool right = i % 2 == 0; double a = (right ? 1 : -1) * (.15 + 1.0 * r.NextDouble()), v = 300 + 620 * r.NextDouble(); return new Bit { X = right ? from.Right - 8 : from.Left + 8, Y = from.Bottom - 6, U = Math.Sin(a + (right ? .35 : -.35)) * v, V = -Math.Cos(a) * v * .35 + 60, A = r.NextDouble() * 360, W = (r.NextDouble() - .5) * 540, F = r.NextDouble() * 6, G = 5 + 7 * r.NextDouble(), Life = 3 + 1.6 * r.NextDouble(), C = r.Next(tones.Length) }; }).ToList(); }
    internal static void Step(List<Bit> l, double dt, double floor) { for (int i = l.Count - 1; i >= 0; i--) { var b = l[i]; b.Age += dt; b.U *= Math.Pow(.2, dt); b.V += (330 - b.V * 2.3) * dt; b.X += (b.U + 34 * Math.Sin(b.Age * 3 + b.F)) * dt; b.Y += b.V * dt; b.A += b.W * dt; if (b.Age > b.Life || b.Y > floor + 20) l.RemoveAt(i); } }
    public static void Throw(int n)
    {
        if (!Settings.Enabled || App.Shooting || !Motions.Full || Native.ForegroundIsFullscreen()) return; Rect box; double round; bool floats; if (!Notch.Shape(out box, out round, out floats)) box = new Rect(Scr.Mid - 90, Scr.T, 180, 34); box.Offset(-Scr.L, -Scr.T); if (all != null) { if (all.Count < 400) all.AddRange(Load(box, n, r)); return; }
        all = Load(box, n, r); Flurry f; try { f = new Flurry(Scr.Px); f.Show(); } catch (Exception e) { App.Log("confetti: " + e.Message); all = null; return; } double k = Scr.K, was = 0; var clock = System.Diagnostics.Stopwatch.StartNew(); var made = new Dictionary<int, Flurry.Sprite>(); var t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        t.Tick += (s, e) =>
        {
            double now = clock.Elapsed.TotalSeconds; Step(all, Math.Min(.05, now - was), Scr.H); was = now; f.Seen = 1; f.Begin();
            foreach (var b in all) { int turn = (int)(((b.A % 180) + 180) % 180 / 15) % 12, flat = (int)Math.Round(4 * Math.Abs(Math.Cos(b.Age * b.G + b.F))), key = (b.C * 12 + turn) * 5 + flat; Flurry.Sprite p; if (!made.TryGetValue(key, out p)) { double h = 1 + 2.4 * flat; made[key] = p = Flurry.Make(9, k, g => { g.PushTransform(new RotateTransform(turn * 15)); g.DrawRoundedRectangle(UI.B(tones[b.C]), null, new Rect(-3.6, -h / 2, 7.2, h), 1, 1); g.Pop(); }); } f.Put(p, b.X * k, b.Y * k, Math.Min(1, (b.Life - b.Age) * 2)); }
            f.End(); if (all.Count == 0) { t.Stop(); f.Dispose(); all = null; }
        }; t.Start();
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(confetti|celebrate|hooray|yay)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Emoji = 0x1F389, Text = "Confetti", Kind = "Out of the notch", Act = () => Throw(170) }; }
}
