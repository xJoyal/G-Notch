using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

// Minutes on a ruler: drag it, flick it and it glides on, or scroll over it. It always comes to rest on a whole minute.
class MinuteRuler : FrameworkElement
{
    internal Color Ink = Colors.White;   // the surface's text colour
    public const int Most = 180; const double Gap = 9; double at = 25, to = 25, v, down, was, flick; DateTime last; readonly SpringRun run; int told = 25; public event Action Turned;
    public int Minutes { get { return (int)Math.Round(Math.Max(1, Math.Min(Most, to))); } }
    internal static int Rest(double at, double flick) { return (int)Math.Round(Math.Max(1, Math.Min(Most, at + flick * .16))); }   // flick: minutes a second as it was let go
    public MinuteRuler()
    {
        Height = 42; Cursor = Cursors.SizeWE; ToolTip = "Drag to set the minutes"; System.Windows.Automation.AutomationProperties.SetName(this, "Minutes"); run = new SpringRun(dt => { v += ((to - at) * 90 - v * 17) * dt; at += v * dt; InvalidateVisual(); return Math.Abs(to - at) > .002 || Math.Abs(v) > .02; });
        MouseLeftButtonDown += (s, e) => { CaptureMouse(); run.Stop(); down = e.GetPosition(this).X; was = to = at; flick = v = 0; last = DateTime.UtcNow; e.Handled = true; };
        MouseMove += (s, e) => { if (!IsMouseCaptured) return; double n = Math.Max(.6, Math.Min(Most + .4, was - (e.GetPosition(this).X - down) / Gap)), dt = Math.Max(.004, (DateTime.UtcNow - last).TotalSeconds); flick = flick * .6 + (n - at) / dt * .4; last = DateTime.UtcNow; at = to = n; Tell(); InvalidateVisual(); };
        MouseLeftButtonUp += (s, e) => { e.Handled = true; if (!IsMouseCaptured) return; ReleaseMouseCapture(); if ((DateTime.UtcNow - last).TotalMilliseconds > 90) flick = 0; if (Math.Abs(e.GetPosition(this).X - down) < 3) Turn(Rest(at + (down - ActualWidth / 2) / Gap, 0)); else { int r = Rest(at, flick); v = flick; Turn(r); } };
        MouseWheel += (s, e) => { e.Handled = true; Turn(Minutes + Math.Sign(e.Delta)); };
    }
    public void Turn(int minutes) { to = Math.Max(1, Math.Min(Most, minutes)); Tell(); run.Go(); }
    void Tell() { if (Minutes == told) return; told = Minutes; Turned.Each(); }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, half = w / 2; if (w < 60) return; g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, Height)); var a = Theme.Accent; var face = new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        for (int m = Math.Max(0, (int)(at - half / Gap)); m <= Math.Min(Most, at + half / Gap); m++)
        {
            double x = half + (m - at) * Gap, far = Math.Abs(x - half) / half, o = 1 - far * far, near = Math.Max(0, 1 - Math.Abs(m - at) / 1.6), h = (m % 5 == 0 ? 13 : 7) + 6 * near; if (o < .03) continue; var c = Mat.Mix(Ink, a, .55 + .45 * near);
            var p = new Pen(Mat.S(Color.FromArgb((byte)(255 * o * (m % 5 == 0 ? .95 : .5)), c.R, c.G, c.B)), 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; g.DrawLine(p, new Point(x, Height - 3), new Point(x, Height - 3 - h));
            if (m % 10 != 0) continue; var t = new FormattedText(m.ToString(), System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 10.5, Mat.S(Color.FromArgb((byte)(200 * o), Ink.R, Ink.G, Ink.B)), 1); g.DrawText(t, new Point(x - t.Width / 2, 3));
        }
        for (int i = 3; i >= 0; i--) g.DrawLine(new Pen(Mat.S(Color.FromArgb((byte)(i == 0 ? 255 : 34), a.R, a.G, a.B)), i == 0 ? 2.4 : 2 + i * 3.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(half, 18), new Point(half, Height - 2));
    }
}
