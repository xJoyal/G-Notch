using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using UIA = System.Windows.Automation;

// "Show numbers": a number on every button of the window in front, and "click 3" presses it. For what has no name, or one that is hard to say.
// Which buttons count and how far apart the numbers are comes from Opensky's app/controls (MIT, Copyright (c) 2026 Saad Kamal and Opensky contributors, see THIRD-PARTY-NOTICES.md).
static class Numbers
{
    const int Most = 99, Stay = 20; static Window win; static List<UIA.AutomationElement> on; static IntPtr of; static DispatcherTimer gone;
    public static bool On { get { return win != null; } }
    static readonly UIA.ControlType[] kinds = { UIA.ControlType.Button, UIA.ControlType.Hyperlink, UIA.ControlType.MenuItem, UIA.ControlType.TabItem, UIA.ControlType.ListItem, UIA.ControlType.CheckBox, UIA.ControlType.RadioButton, UIA.ControlType.TreeItem };
    // all that can be pressed in a window, with its name and place read along in one go
    internal static List<UIA.AutomationElement> Things(IntPtr w)
    {
        var read = new UIA.CacheRequest(); read.Add(UIA.AutomationElement.NameProperty); read.Add(UIA.AutomationElement.BoundingRectangleProperty); using (read.Activate())
            return UIA.AutomationElement.FromHandle(w).FindAll(UIA.TreeScope.Descendants, new UIA.AndCondition(new UIA.PropertyCondition(UIA.AutomationElement.IsEnabledProperty, true), new UIA.PropertyCondition(UIA.AutomationElement.IsOffscreenProperty, false), new UIA.OrCondition(kinds.Select(k => (UIA.Condition)new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty, k)).ToArray()))).Cast<UIA.AutomationElement>().ToList();
    }
    internal static bool Press(UIA.AutomationElement e)
    {
        object p; if (e.TryGetCurrentPattern(UIA.InvokePattern.Pattern, out p)) ((UIA.InvokePattern)p).Invoke(); else if (e.TryGetCurrentPattern(UIA.SelectionItemPattern.Pattern, out p)) ((UIA.SelectionItemPattern)p).Select(); else if (e.TryGetCurrentPattern(UIA.TogglePattern.Pattern, out p)) ((UIA.TogglePattern)p).Toggle(); else if (e.TryGetCurrentPattern(UIA.ExpandCollapsePattern.Pattern, out p)) ((UIA.ExpandCollapsePattern)p).Expand(); else return false; return true;
    }
    // which of these places get a number, in reading order: inside the window, and never two on top of each other
    internal static List<int> Pick(IList<Rect> at, Rect inside)
    {
        var l = new List<int>(); foreach (int i in Enumerable.Range(0, at.Count).Where(i => !at[i].IsEmpty && at[i].Width >= 6 && at[i].Height >= 6 && inside.Contains(Spot(at[i]))).OrderBy(i => Math.Round(at[i].Top / 12)).ThenBy(i => at[i].Left)) { var p = Spot(at[i]); if (l.Count < Most && !l.Any(j => Math.Abs(Spot(at[j]).X - p.X) < 33 && Math.Abs(Spot(at[j]).Y - p.Y) < 24)) l.Add(i); }
        return l;
    }
    static Point Spot(Rect r) { return new Point(r.Left + Math.Min(16, r.Width / 2), r.Top + r.Height / 2); }
    // "click 3", "number three", and only "3" while the numbers are there. 0: none
    internal static int Said(string s, bool there)
    {
        var m = Regex.Match(s, "^(click |click on |press |tap )?(number )?(.+)$"); if (!m.Success || !there && !m.Groups[2].Success) return 0; string x = m.Groups[3].Value; x = x == "to" || x == "too" ? "2" : x == "for" ? "4" : x == "won" ? "1" : HeyNotch.Digits(x); int n; return int.TryParse(x, out n) && n > 0 && n <= Most ? n : 0;
    }
    public static void Show()
    {
        Hide(); var w = Native.GetForegroundWindow(); Task.Run(() =>
        {
            var all = new List<UIA.AutomationElement>(); var at = new List<Rect>(); Native.RECT r = new Native.RECT(); try { if (Native.GetWindowRect(w, out r)) { all = Things(w); foreach (var e in all) at.Add(e.Cached.BoundingRectangle); } } catch (Exception e) { App.Log("numbers: " + e.Message); all.Clear(); at.Clear(); }
            var pick = Pick(at, new Rect(r.Left, r.Top, Math.Max(0, r.Right - r.Left), Math.Max(0, r.Bottom - r.Top))); App.UI.BeginInvoke(new Action(() =>
            {
                if (Native.GetForegroundWindow() != w) return; if (pick.Count == 0) { Osd.Show("\uE783", "This window has no buttons I can read", -1); return; } Hide(); of = w; on = pick.Select(i => all[i]).ToList(); Draw(pick.Select(i => Spot(at[i])).ToList(), r);
            }));
        });
    }
    static void Draw(List<Point> spots, Native.RECT r)
    {
        var c = new Canvas(); var h = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ShowActivated = false, ShowInTaskbar = false, Topmost = true, Focusable = false, IsHitTestVisible = false, Content = c, Left = -9999, Top = -9999, Width = 10, Height = 10, Title = "G-Notch numbers" };
        var back = new LinearGradientBrush(Color.FromArgb(240, 38, 40, 48), Color.FromArgb(240, 14, 15, 20), 90); back.Freeze(); var edge = new SolidColorBrush(Color.FromRgb(94, 230, 255)); edge.Freeze();
        h.SourceInitialized += (s, e) => { var p = new WindowInteropHelper(h).Handle; Native.MakeClickThrough(p); SetWindowPos(p, new IntPtr(-1), r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, 0x10); };
        h.Loaded += (s, e) =>
        {
            double k = PresentationSource.FromVisual(h).CompositionTarget.TransformToDevice.M11; for (int i = 0; i < spots.Count; i++)
            {
                var b = new Border { Background = back, BorderBrush = edge, BorderThickness = new Thickness(1.2), CornerRadius = new CornerRadius(8), MinWidth = 20, Height = 19, Padding = new Thickness(4, 0, 4, 0), RenderTransformOrigin = new Point(.5, .5), Child = new TextBlock { Text = (i + 1).ToString(), Foreground = Brushes.White, FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"), FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                Canvas.SetLeft(b, Math.Max(0, (spots[i].X - r.Left) / k - 10)); Canvas.SetTop(b, (spots[i].Y - r.Top) / k - 9.5); c.Children.Add(b); if (!Motions.Full) continue;
                var z = new ScaleTransform(0, 0); b.RenderTransform = z; var a = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)) { BeginTime = TimeSpan.FromMilliseconds(Math.Min(240, i * 8)), EasingFunction = new BackEase { Amplitude = .6, EasingMode = EasingMode.EaseOut } }; z.BeginAnimation(ScaleTransform.ScaleXProperty, a); z.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            }
        };
        win = h; h.Show(); int left = Stay * 4; gone = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; gone.Tick += (s, e) => { Native.RECT n; if (--left <= 0 || Native.GetForegroundWindow() != of || !Native.GetWindowRect(of, out n) || n.Left != r.Left || n.Top != r.Top || n.Right != r.Right) Hide(); }; gone.Start();   // moved, or another window: the numbers would be on the wrong buttons
    }
    public static void Hide() { if (gone != null) gone.Stop(); gone = null; if (win != null) win.Close(); win = null; on = null; }
    // not on the UI thread; it tells what went wrong
    public static string Click(int n)
    {
        var e = (UIA.AutomationElement)App.UI.Invoke(new Func<UIA.AutomationElement>(() => { if (on == null || n > on.Count) return null; var x = on[n - 1]; Hide(); return x; })); if (e == null) return "There is no number " + n;
        try { return Person.On ? Person.Click(e, IntPtr.Zero) : Press(e) ? null : "Number " + n + " can\u2019t be pressed"; } catch (Exception x) { App.Log("numbers: " + x.Message); return "Number " + n + " can\u2019t be pressed"; }
    }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);

    internal static void Test(Action<string, bool> check)
    {
        var at = new[] { new Rect(300, 10, 80, 30), new Rect(10, 12, 80, 30), new Rect(12, 14, 60, 20), Rect.Empty, new Rect(10, 200, 80, 30), new Rect(900, 10, 80, 30), new Rect(10, 100, 3, 3) };
        check("numbers: in reading order, none twice, none outside", string.Join(",", Pick(at, new Rect(0, 0, 500, 400))) == "1,0,4");
        check("numbers: what is said", Said("click 3", true) == 3 && Said("click three", true) == 3 && Said("click number twenty one", false) == 21 && Said("7", true) == 7 && Said("click to", true) == 2 && Said("click 3", false) == 0 && Said("click send", true) == 0 && Said("click 500", true) == 0);
    }
}
