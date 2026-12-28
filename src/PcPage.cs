using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

// The notch's PC page: how hard the processor, graphics and memory work, a button that frees memory, and your Bluetooth devices.
partial class Notch
{
    readonly PcMeter[] pcMeter = { new PcMeter("Processor"), new PcMeter("Graphics"), new PcMeter("Memory") }; readonly StackPanel pcBlue = new StackPanel(); readonly DispatcherTimer pcTick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; int pcBeat; readonly SweepButton pcFree = new SweepButton(); readonly TextBlock pcBatGlyph = UI.Glyph("\uEBAA", 15, UI.White), pcBat = UI.Text("", 12, UI.White, FontWeights.SemiBold); Border pcBatBox;
    FrameworkElement PcPage()
    {
        var g = new Grid { Margin = new Thickness(20, 8, 20, 0), Height = 142 }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.12, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition());
        var left = new StackPanel(); foreach (var m in pcMeter) left.Children.Add(m); var under = new DockPanel { Margin = new Thickness(0, 7, 0, 0) }; var who = UI.IconButton("\uE9D9", 13, () => { App.Open(new BgApps()); Expand(false); }, "What uses it"); who.Margin = new Thickness(7, 0, 0, 0); DockPanel.SetDock(who, Dock.Right); under.Children.Add(who);
        var cell = new StackPanel { Orientation = Orientation.Horizontal }; pcBatGlyph.VerticalAlignment = pcBat.VerticalAlignment = VerticalAlignment.Center; pcBat.Margin = new Thickness(5, 0, 0, 0); cell.Children.Add(pcBatGlyph); cell.Children.Add(pcBat); pcBatBox = UI.Clickable(cell, 9, () => { App.Open(new BatteryPanel()); Expand(false); }, "This PC's battery"); pcBatBox.Margin = new Thickness(7, 0, 0, 0); pcBatBox.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(pcBatBox, Dock.Right); under.Children.Add(pcBatBox);
        pcFree.Pressed += Free; under.Children.Add(pcFree); left.Children.Add(under); g.Children.Add(left);
        var box = new Border { Background = UI.Tile, CornerRadius = new CornerRadius(17), Margin = new Thickness(14, 0, 0, 0), Padding = new Thickness(13, 10, 9, 8) }; var d = new DockPanel(); var head = new DockPanel(); var set = UI.IconButton("\uE710", 11, () => { WinTools.Page("bluetooth"); Expand(false); }, "Connect a device"); DockPanel.SetDock(set, Dock.Right); head.Children.Add(set); var h = UI.Text("Bluetooth", 12.5, UI.White, FontWeights.SemiBold); h.VerticalAlignment = VerticalAlignment.Center; head.Children.Add(h); DockPanel.SetDock(head, Dock.Top); d.Children.Add(head); d.Children.Add(pcBlue); box.Child = d; Grid.SetColumn(box, 1); g.Children.Add(box);
        pcTick.Tick += (s, e) => { if (!expanded || tab != Tab.Pc) { pcTick.Stop(); return; } PcFeed(); }; return g;
    }
    void PcBattery() { UpdateBattery(); pcBatBox.Visibility = Shown.HasBattery ? Visibility.Visible : Visibility.Collapsed; pcBat.Text = batPct.Text; pcBatGlyph.Text = batGlyph.Text; pcBat.Foreground = pcBatGlyph.Foreground = batGlyph.Foreground; }
    void PaintPc() { pcBeat = 0; PcFeed(); pcTick.Start(); }
    void PcFeed()
    {
        PcBattery();
        Game.Sample(v => { double load = Part(v[3]); pcMeter[0].Now(Part(v[0]), v[0]); pcMeter[1].Now(Part(v[1]), v[1]); pcMeter[2].Now(load, v[2]); }); if (pcBeat++ % 5 != 0) return;
        Task.Run(() => Blue.Read()).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { if (t.Exception != null) App.Log("bluetooth: " + t.Exception.GetBaseException().Message); else PaintBlue(t.Result); })));
    }
    static double Part(string percent) { double v; return double.TryParse(percent.TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v / 100 : 0; }
    void PaintBlue(List<Blue.Device> l) { BlueRows(pcBlue, l, fg, fg2, UI.Accent); }
    // headphones and speakers: a click connects them, or lets them go
    static void Join(Blue.Device b, TextBlock says)
    {
        if (says.Text == "\u2026") return; says.Text = "\u2026"; bool on = !b.On; Osd.Show("\uE702", (on ? "Connecting " : "Disconnecting ") + b.Name, -1);
        Task.Run(() => BlueAudio.Switch(b.Name, on)).ContinueWith(t => App.UI.BeginInvoke(new Action(() => { if (t.Exception != null || !t.Result) { if (t.Exception != null) App.Log("bluetooth sound: " + t.Exception.GetBaseException().Message); Osd.Show("\uE783", "Windows could not switch it", -1); } })));
        var wait = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; wait.Tick += async (s, e) => { wait.Stop(); try { var l = await Task.Run(() => Blue.Read()); var now = l == null ? null : l.FirstOrDefault(d => d.Name == b.Name); if (on && (now == null || !now.On)) Osd.Show("\uE702", b.Name + " did not answer. Is it switched on and near?", -1); else if (on && now.Battery < 0) Notify.Show(() => new BudsCell(-1), "germu.buds", b.Name + " connected", "");   // with a battery the card comes by itself (Notch.Buds)
            if (here != null) { here.pcBeat = here.kBeat = 0; } } catch (Exception x) { App.Log("bluetooth sound: " + x.Message); } }; wait.Start();
    }
    static void BlueRows(StackPanel to, List<Blue.Device> l, Brush ink, Brush soft, Brush lit)
    {
        to.Children.Clear(); if (l == null || l.Count == 0) { var none = UI.Text(l == null ? "Bluetooth is off" : "No devices yet", 11.5, soft, FontWeights.Normal); none.Margin = new Thickness(0, 8, 0, 0); to.Children.Add(none); return; }
        foreach (var b in l.Take(4))
        {
            var row = new DockPanel { Height = 24, Opacity = b.On ? 1 : .5, ToolTip = b.Name + (b.On ? ", connected" : ", not connected") }; var i = UI.Glyph(b.Glyph, 13, b.On ? lit : soft); i.Width = 22; i.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(i);
            var r = UI.Text(!b.On ? "Off" : b.Battery >= 0 ? b.Battery + "%" : "On", 11, b.On && b.Battery >= 0 && b.Battery <= 20 ? UI.B(0xFFFF6B5E) : soft, FontWeights.SemiBold); r.VerticalAlignment = VerticalAlignment.Center; r.Margin = new Thickness(6, 0, 4, 0); DockPanel.SetDock(r, Dock.Right); row.Children.Add(r);
            var n = UI.Text(b.Name, 12, ink, b.On ? FontWeights.SemiBold : FontWeights.Normal); n.TextTrimming = TextTrimming.CharacterEllipsis; n.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(n); if (!b.Audio) { to.Children.Add(row); continue; }
            var one = b; var hit = UI.Clickable(row, 8, () => Join(one, r), b.On ? "Disconnect" : "Connect"); hit.Padding = new Thickness(0); hit.MouseLeftButtonDown += (s, e) => e.Handled = true; hit.MouseEnter += (s, e) => { if (r.Text != "\u2026") r.Text = one.On ? "Disconnect" : "Connect"; }; string was = r.Text; hit.MouseLeave += (s, e) => { if (r.Text != "\u2026") r.Text = was; }; to.Children.Add(hit);
        }
    }
    async void Free()
    {
        pcFree.Busy(); try { double mb = await Task.Run(() => Optimize.Run()); pcFree.Done(Optimize.Say(mb)); } catch (Exception e) { App.Log("optimize: " + e.Message); pcFree.Done("Could not free any"); } PcFeed();
    }
    void PretendPc() { PcBattery(); for (int i = 0; i < 24; i++) { double t = i / 23.0; pcMeter[0].Now(.2 + .14 * Math.Sin(i * .9), "24%"); pcMeter[1].Now(.12 + .08 * Math.Sin(i * .5), "9%"); pcMeter[2].Now(.55 + .06 * t, "61%"); } PaintBlue(Blue.Merge(new List<string> { "Aurora Buds", "MX Mouse" }, new List<string> { "Aurora Buds", "MX Mouse", "Desk speaker" }, new List<Earbuds.Device> { new Earbuds.Device { Name = "Aurora Buds", Battery = 80 }, new Earbuds.Device { Name = "MX Mouse", Battery = 15 } })); }
    internal void Turn(string name) { if (Mini) Choose((Tab)Enum.Parse(typeof(Tab), name)); }   // for tests
    // from the command bar: the open notch on this page
    internal void ShowPc() { Open(); if (Mini) Choose(Tab.Pc); }
}

// Asks programs in the background to hand back the memory they hold but don't use. They take back what they need, so nothing closes and nothing is lost.
static class Optimize
{
    internal static double FreeMb { get { return new Microsoft.VisualBasic.Devices.ComputerInfo().AvailablePhysicalMemory / 1048576.0; } }
    // the app in front and what plays keep theirs: they would stutter while they fetch it again
    internal static bool Leave(string name, bool front, bool plays) { name = name.ToLowerInvariant(); return front || plays || name == "dwm" || name == "audiodg" || name == "explorer" || name == "germunotch"; }
    public static double Run()
    {
        double was = FreeMb; int mine = Process.GetCurrentProcess().SessionId; uint pid; Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid); string front = "", plays = (Media.HasSession && Media.Playing ? Media.App : "").ToLowerInvariant(); try { front = Process.GetProcessById((int)pid).ProcessName; } catch (Exception) { }
        foreach (var p in Process.GetProcesses()) using (p) try { if (p.SessionId == mine && p.WorkingSet64 > 30 << 20 && !Leave(p.ProcessName, p.ProcessName == front, plays.Length > 0 && (plays.Contains(p.ProcessName.ToLowerInvariant()) || p.ProcessName.ToLowerInvariant().Contains(plays)))) Ram.HandBack(p.Id); } catch (Exception) { }   // ended meanwhile, or Windows' own
        System.Threading.Thread.Sleep(700); return Math.Max(0, FreeMb - was);
    }
    internal static string Say(double mb) { return mb < 50 ? "Already tidy" : mb < 1000 ? "Freed " + Math.Round(mb / 10) * 10 + " MB" : "Freed " + (mb / 1024).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB"; }
    public static void Order() { Task.Run(() => Run()).ContinueWith(t => App.UI.BeginInvoke(new Action(() => Osd.Show("\uE9F5", t.Exception == null ? Say(t.Result) : "Could not free any", -1)))); }
}

// Every paired Bluetooth device, connected ones first, with its battery when it tells one. null: Bluetooth is off or missing.
static class Blue
{
    public class Device { public string Name; public bool On, Audio;   // Audio: headphones or a speaker that can be connected from here
        public int Battery = -1; public string Glyph { get { return Look(Name); } } }
    internal static string Look(string name) { name = name.ToLowerInvariant(); Func<string, bool> has = l => l.Split('|').Any(name.Contains); return has("mouse|mx master|mx anywhere") ? "\uE962" : has("keyboard|keys") ? "\uE92E" : has("controller|gamepad|dualsense|dualshock") ? "\uE7FC" : has("phone|galaxy|pixel|redmi|oneplus|realme") && !has("headphone|earphone") ? "\uE8EA" : has("bud|pod|head|ear|airdopes|wh-|wf-|boat|jbl|rockerz") ? "\uE7F6" : has("speaker|soundbar|boom") ? "\uE7F5" : "\uE702"; }
    public static async Task<List<Device>> Read()
    {
        var radio = await Radios.Find(Windows.Devices.Radios.RadioKind.Bluetooth); if (radio == null || radio.State != Windows.Devices.Radios.RadioState.On) return null; var all = new List<Device>();
        Func<string, Task<List<string>>> names = async q => (await WinRt.Run(DeviceInformation.FindAllAsync(q))).Select(d => (d.Name ?? "").Trim()).Where(n => n.Length > 0).ToList();
        var on = (await names(BluetoothDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected))).Concat(await names(BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(BluetoothConnectionStatus.Connected))).ToList(); var paired = (await names(BluetoothDevice.GetDeviceSelectorFromPairingState(true))).Concat(await names(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true))).ToList(); var all_ = Merge(on, paired, Gear.Read()); try { var can = BlueAudio.Can(all_.Select(d => d.Name)); foreach (var d in all_) d.Audio = can.Contains(d.Name); } catch (Exception e) { App.Log("bluetooth sound: " + e.Message); } return all_;
    }
    internal static List<Device> Merge(List<string> on, List<string> paired, List<Earbuds.Device> power)
    {
        return on.Concat(paired).Distinct().Select(n => { var p = power.FirstOrDefault(x => x.Name == n || x.Name.StartsWith(n) || n.StartsWith(x.Name)); return new Device { Name = n, On = on.Contains(n), Battery = p == null ? -1 : p.Battery }; }).OrderByDescending(d => d.On).ThenBy(d => d.Name).ToList();
    }
}

// A name, a number and a bar that springs to it, with the last half minute drawn behind as a soft curve. It warms up as it fills.
class PcMeter : FrameworkElement
{
    readonly string name; string says = ""; double at, to, v; readonly List<double> past = new List<double>(); readonly SpringRun run;
    public PcMeter(string name) { this.name = name; Height = 33; run = new SpringRun(dt => { v += ((to - at) * 120 - v * 15) * dt; at += v * dt; InvalidateVisual(); return Math.Abs(to - at) + Math.Abs(v) * .05 > .002; }); }
    public void Now(double part, string text) { to = Math.Max(0, Math.Min(1, part)); says = text; past.Add(to); if (past.Count > 30) past.RemoveAt(0); InvalidateVisual(); run.Go(); }
    internal static Color Warm(double p, Color calm) { var hot = Color.FromRgb(0xFF, 0x6B, 0x4E); double k = Math.Max(0, Math.Min(1, (p - .7) / .2)); return Mat.Mix(calm, hot, k); }
    protected override void OnRender(DrawingContext g)
    {
        double w = ActualWidth; if (w < 20) return; var c = Warm(at, Theme.Accent); var white = UI.White; Func<string, double, Brush, FormattedText> t = (s, size, b) => new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(UI.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, b, 1);
        if (past.Count > 1) { var geo = new StreamGeometry(); using (var o = geo.Open()) { double step = w / 29, x0 = w - step * (past.Count - 1); o.BeginFigure(new Point(x0, 22), true, true); for (int i = 0; i < past.Count; i++) o.LineTo(new Point(x0 + i * step, 22 - 19 * past[i]), true, true); o.LineTo(new Point(w, 22), true, false); } geo.Freeze(); g.DrawGeometry(new LinearGradientBrush(Color.FromArgb(76, c.R, c.G, c.B), Color.FromArgb(6, c.R, c.G, c.B), 90), null, geo); }
        g.DrawText(t(name, 11.5, white), new Point(0, 3)); var n = t(says, 11.5, white); g.DrawText(n, new Point(w - n.Width, 3)); g.DrawRoundedRectangle(UI.B(0x26FFFFFF), null, new Rect(0, 23, w, 5), 2.5, 2.5); double wide = Math.Max(5, w * Math.Max(0, Math.Min(1, at)));
        g.DrawRoundedRectangle(Mat.S(Color.FromArgb(46, c.R, c.G, c.B)), null, new Rect(-1, 21, wide + 2, 9), 4.5, 4.5); g.DrawRoundedRectangle(new LinearGradientBrush(Mat.Mix(c, Colors.Black, .25), c, 0), null, new Rect(0, 23, wide, 5), 2.5, 2.5); g.DrawEllipse(white, null, new Point(wide - 2.5, 25.5), 1.6, 1.6);
    }
}

// The Optimize button: a light runs along it while it works, then it says what came of it.
class SweepButton : Border
{
    public event Action Pressed; readonly TextBlock says = UI.Text("Optimize memory", 12, UI.White, FontWeights.SemiBold); readonly Border light = new Border { Width = 90, HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0 }; readonly TranslateTransform go = new TranslateTransform(); bool busy; DispatcherTimer back;
    public SweepButton()
    {
        Height = 30; CornerRadius = new CornerRadius(15); Background = UI.Tile; Cursor = Cursors.Hand; ToolTip = "Asks programs in the background to hand back memory they aren't using. Nothing closes; they take back what they need."; System.Windows.Automation.AutomationProperties.SetName(this, "Optimize memory");
        light.RenderTransform = go; var a = Theme.Accent; light.Background = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0), GradientStops = { new GradientStop(Color.FromArgb(0, a.R, a.G, a.B), 0), new GradientStop(Color.FromArgb(150, a.R, a.G, a.B), .5), new GradientStop(Color.FromArgb(0, a.R, a.G, a.B), 1) } }; says.HorizontalAlignment = HorizontalAlignment.Center; says.VerticalAlignment = VerticalAlignment.Center;
        var g = new Grid { Children = { light, says } }; g.SizeChanged += (s, e) => g.Clip = new RectangleGeometry(new Rect(0, 0, g.ActualWidth, g.ActualHeight), 15, 15); Child = g; MouseEnter += (s, e) => Background = UI.Hover; MouseLeave += (s, e) => Background = UI.Tile; MouseLeftButtonUp += (s, e) => { e.Handled = true; if (!busy && Pressed != null) Pressed(); };
    }
    public void Busy() { busy = true; if (back != null) back.Stop(); says.Text = "Tidying up\u2026"; if (!Motions.Any) return; light.Opacity = 1; go.BeginAnimation(TranslateTransform.XProperty, new System.Windows.Media.Animation.DoubleAnimation(-90, Math.Max(200, ActualWidth), TimeSpan.FromMilliseconds(760)) { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever }); }
    public void Done(string text) { busy = false; go.BeginAnimation(TranslateTransform.XProperty, null); light.Opacity = 0; says.Text = text; back = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; back.Tick += (s, e) => { back.Stop(); says.Text = "Optimize memory"; }; back.Start(); }
}
