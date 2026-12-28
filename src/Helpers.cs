using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

// Keeps the screen and the PC awake, for a while or until you stop it.
static class Awake
{
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
    static DateTime until = DateTime.MinValue; static DispatcherTimer end; public static event Action Changed;
    public static bool On { get { return until > DateTime.UtcNow; } }
    // written down, so it holds when G-Notch starts again; not beyond a restart of the PC
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64(); static bool keeping; static DateTime Boot { get { return DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64()); } }
    internal static double Still(string kept, DateTime now, DateTime boot) { var p = (kept ?? "").Split('|'); long u, b; if (p.Length != 2 || !long.TryParse(p[0], out u) || !long.TryParse(p[1], out b) || Math.Abs(boot.Ticks - b) > TimeSpan.TicksPerMinute * 5) return -1; if (u == long.MaxValue) return 0; double m = (u - now.Ticks) / (double)TimeSpan.TicksPerMinute; return m > .2 && m < 60 * 24 * 30 ? m : -1; }
    public static void Back() { double m = Still(Settings.Get("awake.until", ""), DateTime.UtcNow, Boot); if (m >= 0) Set(m); keeping = true; }
    // minutes; 0: until stopped; less: stop
    public static void Set(double minutes)
    {
        until = minutes < 0 ? DateTime.MinValue : minutes == 0 ? DateTime.MaxValue : DateTime.UtcNow.AddMinutes(minutes); if (keeping) Settings.Set("awake.until", !On ? "" : (until == DateTime.MaxValue ? long.MaxValue : until.Ticks) + "|" + Boot.Ticks); SetThreadExecutionState(0x80000000 | (minutes < 0 ? 0u : 3u));   // from the UI thread: it lasts as long as that thread
        if (end == null) { end = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; end.Tick += (s, e) => { if (!On) Set(-1); }; } end.IsEnabled = On; Osd.Show("\uEC32", minutes < 0 ? "Sleeps as usual" : "Staying awake", -1); Changed.Each();
    }
    public static string Left { get { return !On ? "" : until == DateTime.MaxValue ? "On" : Says(until - DateTime.UtcNow); } }
    internal static string Says(TimeSpan t) { int m = (int)Math.Ceiling(t.TotalMinutes); return m < 60 ? m + "m" : m / 60 + "h" + (m % 60 > 0 ? " " + m % 60 + "m" : ""); }
    public static void Menu()
    {
        double k = Scr.K; var p = System.Windows.Forms.Control.MousePosition; var m = new PopMenu(p.X / k, p.Y / k + 6) { Down = true }.Header(On ? "Awake" + (until == DateTime.MaxValue ? "" : " for " + Left) : "Keep this PC awake");
        m.Item("\uE823", "30 minutes", () => Set(30)).Item("\uE823", "1 hour", () => Set(60)).Item("\uE823", "2 hours", () => Set(120)).Item("\uEC32", "Until I stop it", () => Set(0)); if (On) m.Line().Item("\uE711", "Stop", () => Set(-1)); m.Show();
    }
}

// A look at yourself before a call. The camera runs only while this is open; nothing is kept or sent.
class MirrorPanel : DropPanel
{
    readonly Eye eye; readonly TextBlock say = UI.Text("Starting the camera\u2026", 12.5, UI.Grey, FontWeights.Normal);
    public MirrorPanel() : base(460)
    {
        var picture = new ImageBrush { Stretch = Stretch.UniformToFill, RelativeTransform = new ScaleTransform(-1, 1, .5, .5) }; RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.LowQuality); var glass = new Border { Height = 236, CornerRadius = new CornerRadius(18), Background = UI.B(0xFF101014) }; say.HorizontalAlignment = HorizontalAlignment.Center; say.TextWrapping = TextWrapping.Wrap; say.Margin = new Thickness(30, 0, 30, 0); say.TextAlignment = TextAlignment.Center;
        Body.Children.Add(new Grid { Children = { glass, say } }); eye = new Eye((pic, c) => { picture.ImageSource = pic; if (say.Visibility == Visibility.Visible) { if (App.Tracing) App.Log("mirror: " + pic.PixelWidth + "x" + pic.PixelHeight); say.Visibility = Visibility.Collapsed; glass.Background = picture; if (SystemParameters.ClientAreaAnimation) glass.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260))); } }, 40);
        Closed += (s, e) => eye.Dispose(); Loaded += async (s, e) => { try { await eye.Open(); } catch (Exception x) { App.Log("mirror: " + x.Message); say.Text = x is UnauthorizedAccessException ? "Windows keeps apps away from the camera. Allow it in Windows Settings, Privacy, Camera." : "No picture: " + (x is InvalidOperationException ? "no camera found. Look for a key with a camera on it: Fn and that key switch it on." : "another app may be using the camera."); } };
        var tidy = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) }; tidy.Tick += (s, e) => { tidy.Stop(); if (!eye.Seen && say.Text.StartsWith("Starting")) say.Text = "The camera sends no picture. Is its cover closed?"; }; tidy.Start(); Closed += (s, e) => tidy.Stop();
    }
}

// Your own words, rolling under the camera. It is left out of screen shares and recordings.
class PrompterPanel : DropPanel
{
    static readonly string File_ = Path.Combine(Settings.DataDir, "prompter.txt");
    static bool Voice { get { return Settings.Bool("prompter.voice", false); } }
    public PrompterPanel() : base(480)
    {
        Body.Children.Add(Kit.Title("Teleprompter")); var hint = UI.Text("Paste or type what you want to say", 14, UI.Grey, FontWeights.Normal); hint.Margin = new Thickness(13, 8, 0, 0); hint.VerticalAlignment = VerticalAlignment.Top; hint.IsHitTestVisible = false; var box = Kit.Input("Paste or type what you want to say"); box.AcceptsReturn = true; box.TextWrapping = TextWrapping.Wrap; box.Height = 200; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; box.VerticalContentAlignment = VerticalAlignment.Top; box.FontSize = 14; if (File.Exists(File_)) box.Text = File.ReadAllText(File_);
        Body.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = UI.Tile, Padding = new Thickness(4), Child = new Grid { Children = { hint, box } }, Margin = new Thickness(0, 0, 0, 12) }); box.TextChanged += (s, e) => hint.Visibility = box.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible; hint.Visibility = box.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible; box.Background = Brushes.Transparent;
        Action keep = () => { try { File.WriteAllText(File_, box.Text); } catch (Exception e) { App.Log("prompter: " + e.Message); } }; Closed += (s, e) => keep();
        var foot = new DockPanel(); var go = Kit.Pill("Start", () => { string t = box.Text.Trim(); if (t.Length == 0) { box.Focus(); return; } Close(); if (Voice) VoicePrompter.Begin(t); else Prompter.Begin(t); }); go.Background = UI.Accent; ((TextBlock)go.Child).Foreground = UI.OnAccent; go.Margin = new Thickness(0); DockPanel.SetDock(go, Dock.Right); foot.Children.Add(go);
        var tip = UI.Text("", 12, UI.Grey, FontWeights.Normal); tip.TextWrapping = TextWrapping.Wrap; tip.Margin = new Thickness(2, 0, 12, 10); tip.MinHeight = 32; Action say = () => tip.Text = Voice ? "Shows one line and moves on as you read it aloud, in " + (Ear.Any == null ? "English" : Ear.Any.Culture.EnglishName.Split(' ')[0]) + ". The microphone is on only while it is open; nothing is recorded or sent." : "Rolls by itself. Rest the cursor on it to pause. Scroll to go back."; Body.Children.Add(tip);
        var ways = new StackPanel { Orientation = Orientation.Horizontal }; Action paint = () => { for (int i = 0; i < 2; i++) { var b = (Border)ways.Children[i]; bool on = Voice == (i == 1); b.Background = on ? UI.Accent : UI.Tile; ((TextBlock)b.Child).Foreground = on ? UI.OnAccent : UI.White; } say(); }; foreach (string way in new[] { "Scroll", "Voice" }) { bool v = way == "Voice"; ways.Children.Add(Kit.Pill(way, () => { Settings.Set("prompter.voice", v); paint(); })); } paint(); foot.Children.Add(ways); Body.Children.Add(foot); Loaded += (s, e) => { Activate(); box.Focus(); box.CaretIndex = box.Text.Length; };
    }
}
class Prompter : Window
{
    const double W = 560, H = 176; static Prompter open;
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint how);
    readonly TextBlock text = new TextBlock { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Foreground = UI.White, FontFamily = UI.Font, FontWeight = FontWeights.SemiBold, Width = W - 60 }; readonly TranslateTransform roll = new TranslateTransform(); readonly StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 6), Opacity = 0 };
    double y = 0, speed = Settings.Num("prompter.speed", 34), size = Settings.Num("prompter.size", 24), flow; bool stopped; TimeSpan last;
    public static void Begin(string words) { Shut(); open = new Prompter(words); open.Show(); }
    internal static void Shut() { foreach (var w in Application.Current.Windows.OfType<Window>().Where(x => x is Prompter || x is VoicePrompter).ToList()) w.Close(); }   // one at a time
    internal static void Unseen(Window w) { if (!SetWindowDisplayAffinity(new WindowInteropHelper(w).Handle, 0x11)) App.Log("prompter: shows in screen shares"); }   // WDA_EXCLUDEFROMCAPTURE

    internal Prompter(string words)
    {
        UI.Overlay(this, true); Width = W; Height = H; Left = Scr.Mid - W / 2; Top = Scr.T; text.Text = words; text.RenderTransform = roll; Size(0);
        var view = new Canvas { ClipToBounds = true, Width = W - 60, Height = H - 26, Margin = new Thickness(0, 10, 0, 0), VerticalAlignment = VerticalAlignment.Top, OpacityMask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1), GradientStops = { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, .22), new GradientStop(Colors.Black, .7), new GradientStop(Colors.Transparent, 1) } } }; view.Children.Add(text);
        Action<string, string, Action> add = (g, tip, act) => { var b = UI.IconButton(g, 12, act, tip); b.Margin = new Thickness(2, 0, 2, 0); tools.Children.Add(b); };
        add("\uE892", "Back to the start", () => y = Head); add("\uE738", "Slower", () => Speed(-6)); add("\uE710", "Faster", () => Speed(6)); add("\uE8E7", "Smaller words", () => Size(-2)); add("\uE8E8", "Bigger words", () => Size(2)); add("\uE70F", "Change the words", () => { Close(); App.Open(new PrompterPanel()); }); add("\uE711", "Close", Close);
        Content = new Border { Background = UI.Black, CornerRadius = new CornerRadius(0, 0, 26, 26), Child = new Grid { Children = { view, new Border { VerticalAlignment = VerticalAlignment.Bottom, Height = 44, CornerRadius = new CornerRadius(0, 0, 26, 26), Background = UI.B(0xE00B0B0F), Child = tools, Tag = "foot", Opacity = 0 } } } }; var foot = (Border)((Grid)((Border)Content).Child).Children[1]; tools.Opacity = 1;
        y = Head; MouseEnter += (s, e) => { stopped = true; UI.Animate(foot, OpacityProperty, 1, 140); }; MouseLeave += (s, e) => { stopped = false; UI.Animate(foot, OpacityProperty, 0, 220); }; MouseWheel += (s, e) => { y += e.Delta / 3.0; };
        EventHandler tick = (s, e) => Step(((RenderingEventArgs)e).RenderingTime); CompositionTarget.Rendering += tick; Closed += (s, e) => { CompositionTarget.Rendering -= tick; if (open == this) open = null; };
        SourceInitialized += (s, e) => Unseen(this);
        Loaded += (s, e) => { if (SystemParameters.ClientAreaAnimation) { var t = new TranslateTransform(0, -H); ((Border)Content).RenderTransform = t; t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(420)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); } };
    }
    double Head { get { return H * .42; } }   // the first line starts in the middle, so there is time to look up
    void Speed(double by) { speed = Math.Max(8, Math.Min(120, speed + by)); Settings.Set("prompter.speed", speed); }
    void Size(double by) { size = Math.Max(16, Math.Min(44, size + by)); text.FontSize = size; text.LineHeight = size * 1.38; if (by != 0) Settings.Set("prompter.size", size); }
    void Step(TimeSpan now)
    {
        double dt = last == TimeSpan.Zero ? 0 : Math.Min(.1, (now - last).TotalSeconds); if (dt > 0 && dt < .012) return; last = now; flow += ((stopped ? 0 : 1) - flow) * (1 - Math.Exp(-dt / .12)); y -= speed * flow * dt;   // slows down and picks up again softly
        y = Math.Min(Head, y); if (y < -text.ActualHeight - 4 && text.ActualHeight > 0) { Close(); return; } if (Math.Abs(roll.Y - y) > .05) roll.Y = y;
    }
}

// Drives that are plugged in and out.
static class Drives
{
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int ev, uint flags, IntPtr a, IntPtr b);
    // from the window that hears Windows' device messages (Services)
    public static void Heard(IntPtr w, IntPtr l)
    {
        int what = (int)w; if (what != 0x8000 && what != 0x8004 || l == IntPtr.Zero || Marshal.ReadInt32(l, 4) != 2 || !Settings.Bool("usb.on", true)) return; int mask = Marshal.ReadInt32(l, 12); if ((Marshal.ReadInt16(l, 16) & 2) != 0) return;   // a volume came or went; not a network drive
        for (int i = 0; i < 26; i++) if ((mask & 1 << i) != 0) { string root = (char)('A' + i) + ":\\"; if (what == 0x8004) Osd.Show("\uE88E", "Drive " + root[0] + ": removed", -1); else { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; t.Tick += (s, e) => { t.Stop(); Came(root); }; t.Start(); } }   // its name is readable a moment later
    }
    internal static void Came(string root)
    {
        try
        {
            var d = new DriveInfo(root); if (!d.IsReady || d.DriveType != DriveType.Removable && d.DriveType != DriveType.Fixed) return; string name = (d.VolumeLabel.Length > 0 ? d.VolumeLabel : "USB drive") + " (" + root[0] + ":)";
            Notify.Own("germu.usb", name, Size(d.AvailableFreeSpace) + " free of " + Size(d.TotalSize), Tuple.Create<string, Action>("Open", () => System.Diagnostics.Process.Start("explorer.exe", root)), Tuple.Create<string, Action>("Eject", () => Eject(root, name)));
        }
        catch (Exception e) { App.Log("drive: " + e.Message); }
    }
    internal static string Size(long b) { return b >= 1L << 40 ? (b / (double)(1L << 40)).ToString("0.0") + " TB" : b >= 1L << 30 ? (b >> 30) + " GB" : (b >> 20) + " MB"; }
    // the same Eject as in File Explorer's menu
    internal static void Eject(string root, string name)
    {
        var t = new System.Threading.Thread(() =>
        {
            try { dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); shell.Namespace(17).ParseName(root).InvokeVerb("Eject"); System.Threading.Thread.Sleep(3500); } catch (Exception e) { App.Log("eject: " + e.Message); }
            bool still = Directory.Exists(root); App.UI.BeginInvoke(new Action(() => { if (still) Osd.Show("\uE7BA", "Couldn't eject " + name + ". Is something on it open?", -1); else Osd.Show("\uE73E", "Safe to unplug " + name, -1); }));
        }) { IsBackground = true }; t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start();
    }
}

// Caps Lock and Num Lock, seen by the same keyboard hook as the volume keys.
static class LockKeys
{
    [DllImport("user32.dll")] static extern short GetKeyState(int vk);
    public static void Pressed(int vk)
    {
        if (!Settings.Bool("keys.on", true)) return; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };   // the key's light changes only after the press
        t.Tick += (s, e) => { t.Stop(); bool on = (GetKeyState(vk) & 1) != 0; Osd.Show(vk == 0x14 ? (on ? "\uE72E" : "\uE785") : "\uE8EF", (vk == 0x14 ? "Caps Lock " : "Num Lock ") + (on ? "on" : "off"), -1); }; t.Start();
    }
}
