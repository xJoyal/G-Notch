using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// More cards for the Cards notch: a timer on a ruler, world clocks, your Bluetooth devices, and a countdown.
partial class Notch
{
    readonly MinuteRuler kRuler = new MinuteRuler { Margin = new Thickness(-8, 0, -8, 0) }; readonly TextBlock kClock = Say_("", 21, true), kPhase = Say_("", 11, false), kGo = Say_("Start", 12, true); readonly Border kGoBox = new Border { CornerRadius = new CornerRadius(13), Background = UI.B(0x2EFFFFFF), Padding = new Thickness(13, 4, 13, 5), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel kZones = new StackPanel { VerticalAlignment = VerticalAlignment.Center }, kDevices = new StackPanel(); readonly List<Action<DateTime>> kHands = new List<Action<DateTime>>(); readonly CountCard kCount = new CountCard(); int kBeat;
    void BuildCards2()
    {
        kGoBox.Child = kGo; kGoBox.MouseLeftButtonDown += (s, e) => e.Handled = true; kGoBox.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (!FocusTimer.Active) FocusTimer.StartTimer(kRuler.Minutes); else if (FocusTimer.Running) FocusTimer.Pause(); else FocusTimer.Resume(); CardTimer(); }; kRuler.Turned += CardTimer; FocusTimer.Changed += () => { if (cardTick.IsEnabled) CardTimer(); };
        var time = new DockPanel(); DockPanel.SetDock(kRuler, Dock.Top); time.Children.Add(kRuler); var low = new DockPanel { VerticalAlignment = VerticalAlignment.Bottom }; DockPanel.SetDock(kGoBox, Dock.Right); low.Children.Add(kGoBox); var say = new StackPanel(); say.Children.Add(kClock); say.Children.Add(kPhase); low.Children.Add(say); time.Children.Add(low); Card_("timer", time, new Thickness(14, 8, 12, 11), () => Choose(Tab.Timer));
        Card_("clocks", kZones, new Thickness(13, 4, 12, 4), () => ConfigWindow.OpenPage("Widgets"));
        var gear = new DockPanel(); var head = Say_("Devices", 13.5, true); head.Margin = new Thickness(0, 0, 0, 5); DockPanel.SetDock(head, Dock.Top); gear.Children.Add(head); gear.Children.Add(kDevices); Card_("devices", gear, new Thickness(14, 11, 10, 8), () => Choose(Tab.Pc));
        Card_("count", kCount, new Thickness(0), () => App.Open(new Widgets()));
    }
    void CardTimer()
    {
        bool on = FocusTimer.Active; kClock.Text = on ? FocusTimer.Label() : kRuler.Minutes + ":00"; kPhase.Text = on ? FocusTimer.Phase + (FocusTimer.Running ? "" : ", paused") : "Drag the ruler"; kGo.Text = !on ? "Start" : FocusTimer.Running ? "Pause" : "Go on"; kRuler.Opacity = on ? .35 : 1; kRuler.IsHitTestVisible = !on; if (on) kRuler.Turn((int)Math.Ceiling(FocusTimer.Left.TotalMinutes));
    }
    void PaintCards2(DateTime now)
    {
        kBeat = 0; CardTimer(); kZones.Children.Clear(); kHands.Clear();
        foreach (var z in Zones.Mine.Take(3))
        {
            var spot = z; var row = new DockPanel { Height = 44 }; var dial = new Dial(34); DockPanel.SetDock(dial, Dock.Left); row.Children.Add(dial); var t = Say_("", 13.5, true); t.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(t, Dock.Right); row.Children.Add(t); var n = Say_(z.Name, 12, false); n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(9, 0, 6, 0); row.Children.Add(n); kZones.Children.Add(row);
            kHands.Add(utc => { DateTime at = spot.At(utc); dial.Show(at); t.Text = at.ToString("t").Replace(" AM", "").Replace(" PM", ""); });
        }
        foreach (var h in kHands) h(DateTime.UtcNow); string name; DateTime day, from; Count(now, BigDays.All, out name, out day, out from); kCount.Set(name, day, from);
    }
    // the next big day within the year; without one, New Year. from: where the ring began, 30 days before
    internal static void Count(DateTime now, IEnumerable<BigDays.Day> all, out string name, out DateTime day, out DateTime from) { var d = all.Where(x => x.On >= now.Date && (x.On - now.Date).Days <= 366).OrderBy(x => x.On).FirstOrDefault(); day = d == null ? new DateTime(now.Year + 1, 1, 1) : d.On; name = d == null ? "New Year " + day.Year : d.Name; from = day.AddDays(-30); }
    void CardSecond2()
    {
        if (Shown_.Contains("timer") && FocusTimer.Active) CardTimer(); foreach (var h in kHands) h(DateTime.UtcNow); if (Shown_.Contains("count")) kCount.InvalidateVisual();
        if (Shown_.Contains("devices") && kBeat++ % 8 == 0) Task.Run(() => Blue.Read()).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { if (t.Exception != null) App.Log("bluetooth: " + t.Exception.GetBaseException().Message); else BlueRows(kDevices, t.Result, UI.White, dim, UI.White); })));
    }
}

// How long until a day: a ring that closes over its last month, the days in the middle, and on the last day the hours.
class CountCard : FrameworkElement
{
    string name = ""; DateTime day = DateTime.Today.AddDays(1), from = DateTime.Today; public void Set(string n, DateTime d, DateTime f) { name = n; day = d; from = f; InvalidateVisual(); }
    internal static void Says(DateTime now, DateTime day, out string big, out string small) { double h = (day - now).TotalHours; if (h <= 0) { big = "Today"; small = ""; return; } int days = (day.Date - now.Date).Days; if (days > 1) { big = days.ToString(); small = "days"; } else if (h >= 1) { big = ((int)h).ToString(); small = (int)h == 1 ? "hour" : "hours"; } else { big = Math.Max(1, (int)Math.Ceiling(h * 60)).ToString(); small = big == "1" ? "minute" : "minutes"; } }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 40) return; var now = DateTime.Now; string big, small; Says(now, day, out big, out small); double part = Math.Max(.01, Math.Min(1, (now - from).TotalHours / Math.Max(1, (day - from).TotalHours))), r = Math.Min(w * .34, 45); var c = new Point(w / 2, h * .43); var hot = Color.FromRgb(0xFF, 0x6A, 0x50);
        g.DrawRectangle(new RadialGradientBrush(Color.FromArgb(70, hot.R, hot.G, hot.B), Color.FromArgb(0, hot.R, hot.G, hot.B)) { Center = new Point(.5, .42), GradientOrigin = new Point(.5, .42), RadiusX = .75, RadiusY = .62 }, null, new Rect(0, 0, w, h)); g.DrawEllipse(null, new Pen(UI.B(0x2AFFFFFF), 5), c, r, r);
        double a = part * 2 * Math.PI - .0001; var end = new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)); var s = new StreamGeometry(); using (var o = s.Open()) { o.BeginFigure(new Point(c.X, c.Y - r), false, false); o.ArcTo(end, new Size(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true, true); } s.Freeze(); Func<uint, double, Pen> pen = (q, t) => new Pen(UI.B(q), t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; g.DrawGeometry(null, pen(0x40FF6A50, 10), s); g.DrawGeometry(null, pen(0xFFFF6A50, 5), s); g.DrawEllipse(Brushes.White, null, end, 3, 3);
        Func<string, double, Brush, bool, FormattedText> text = (q, size, b, bold) => { var f = new FormattedText(q, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, b, 1) { MaxTextWidth = w - 16, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis }; return f; };
        var n = text(big, small == "" ? 20 : 27, Brushes.White, true); g.DrawText(n, new Point(c.X - n.Width / 2, c.Y - n.Height / 2 - (small == "" ? 0 : 6))); if (small != "") { var u = text(small, 10.5, UI.B(0xFFB6BCC9), false); g.DrawText(u, new Point(c.X - u.Width / 2, c.Y + 9)); } var l = text(name, 12, Brushes.White, true); g.DrawText(l, new Point(c.X - l.Width / 2, h - 25));
    }
}
