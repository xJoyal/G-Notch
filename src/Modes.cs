using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

// Modes: your apps, your wallpaper and how G-Notch looks, under a name, and all of it changed with one click in the notch. Beside your own there are Normal, Expert and Battery saver (Mode.cs).
// A mode is its settings (here) and its windows (a workspace of the same name). Windows that don't belong are minimized, never closed.
static class Modes
{
    public class Own { public string Name, Pic = ""; public Dictionary<string, string> Has = new Dictionary<string, string>(); }
    const string Before = "\u0001before"; public const int Most = 9;
    static readonly string File_ = Path.Combine(Settings.DataDir, "modes.txt"), Pics = Path.Combine(Settings.DataDir, "modes"); static List<Own> all; static List<Own> All { get { return all ?? (all = Settings.Lines(File_).Select(Read).Where(o => o != null).ToList()); } }
    public static IEnumerable<Own> Mine { get { return All.Where(o => o.Name != Before); } }
    public static string On { get { string n = Settings.Get("mode.now", ""); return Mine.Any(o => o.Name == n) ? n : ""; } }
    static readonly List<IntPtr> away = new List<IntPtr>();   // what a mode minimized: back when it is turned off

    static readonly string[] also = { "notch.style", "notch.surface", "notch.theme", "accent.custom", "live.video", "ascii.photo", "ascii.look", "wallpaper.world", "wallpaper.keep", "wallpaper.from" };
    internal static bool Ours(string key) { return Mode.Knows(key) || Looks.Ours(key) || Array.IndexOf(also, key) >= 0; }
    internal static string Clean(string s) { s = Regex.Replace(s ?? "", @"[\x00-\x1F]", " ").Trim(); return s.Length > 20 ? s.Substring(0, 20).Trim() : s; }
    internal static string Write(Own o) { return o.Name + "\t" + o.Pic + "\t" + string.Join("\t", o.Has.Select(p => p.Key + "=" + Regex.Replace(p.Value, @"[\t\r\n]", " "))); }
    internal static Own Read(string line)
    {
        var p = line.Split('\t'); if (p.Length < 3 || p[0].Length == 0) return null; var o = new Own { Name = p[0], Pic = p[1] == Path.GetFileName(p[1]) ? p[1] : "" };
        foreach (var q in p.Skip(2)) { int i = q.IndexOf('='); if (i > 0 && Ours(q.Substring(0, i))) o.Has[q.Substring(0, i)] = q.Substring(i + 1); } return o;
    }
    // from now to a mode: what it does not name goes back to its default
    internal static List<object> Change(IEnumerable<KeyValuePair<string, string>> now, Own o) { var has = now.Where(p => Ours(p.Key)).ToDictionary(p => p.Key, p => p.Value); var l = new List<object>(); foreach (var p in has) if (p.Value != "" && !o.Has.ContainsKey(p.Key)) { l.Add(p.Key); l.Add(""); } foreach (var p in o.Has) { string v; if (has.TryGetValue(p.Key, out v) ? v != p.Value : p.Value != "") { l.Add(p.Key); l.Add(p.Value); } } return l; }
    static string Space(string name) { return name + " mode"; }
    static void Keep() { Settings.Write(File_, All.Select(Write)); foreach (var f in Directory.Exists(Pics) ? Directory.GetFiles(Pics, "*.jpg") : new string[0]) if (!All.Any(o => o.Pic == Path.GetFileName(f))) try { File.Delete(f); } catch (IOException) { } }

    static void Take(string name)
    {
        var o = new Own { Name = name }; foreach (var p in Settings.All) if (Ours(p.Key) && p.Value != "") o.Has[p.Key] = p.Value; string wall = Wallpaper.Current();
        if (wall != null && Wallpaper.On) try { Directory.CreateDirectory(Pics); o.Pic = DateTime.UtcNow.Ticks + ".jpg"; File.Copy(wall, Path.Combine(Pics, o.Pic)); } catch (Exception e) { App.Log("mode picture: " + e.Message); o.Pic = ""; }
        int at = All.FindIndex(x => string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase)); if (at < 0) All.Add(o); else All[at] = o; Keep();
    }
    // the apps that are open, the wallpaper and the look, as they are now
    public static string Save(string name)
    {
        name = Clean(name); if (name.Length == 0) return "Give it a name first"; if (Mode.Names.Contains(name, StringComparer.OrdinalIgnoreCase)) return name + " is taken"; var old = Mine.FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.CurrentCultureIgnoreCase)); if (old == null && Mine.Count() >= Most) return "Nine fit. Remove one first"; if (old != null) name = old.Name;
        if (On == "") Take(Before); Take(name); if (Workspaces.Save(Space(name)) == 0) Workspaces.Delete(Space(name)); Settings.Set("mode.now", name); return "";
    }
    public static void Rename(string from, string to) { to = Clean(to); var o = Mine.FirstOrDefault(x => x.Name == from); if (o == null || to.Length == 0 || to == from || Mode.Names.Contains(to, StringComparer.OrdinalIgnoreCase) || Mine.Any(x => x != o && string.Equals(x.Name, to, StringComparison.CurrentCultureIgnoreCase))) return; bool on = On == from; Workspaces.Rename(Space(from), Space(to)); o.Name = to; Keep(); if (on) Settings.Set("mode.now", to); }
    public static void Remove(string name) { if (On == name) Off(false); All.RemoveAll(o => o.Name == name); Workspaces.Delete(Space(name)); Keep(); }

    static void Wear(Own o)
    {
        var l = Change(Settings.All, o); if (l.Count > 0) Settings.Set((string)l[0], l[1], l.Skip(2).ToArray()); DeskLayout.Write();
        string pic = o.Pic.Length == 0 ? null : Path.Combine(Pics, o.Pic), now = Wallpaper.Current(); if (pic != null && File.Exists(pic) && Wallpaper.On && (now == null || new FileInfo(now).Length != new FileInfo(pic).Length)) try { Wallpaper.Bring(pic); } catch (Exception e) { App.Log("mode wallpaper: " + e.Message); }
    }
    public static void Go(string name)
    {
        var o = Mine.FirstOrDefault(x => x.Name == name); if (o == null) return; if (On == "") Take(Before); Settings.Set("mode.now", name); Wear(o);
        var mine = new HashSet<string>(Workspaces.Of(Space(name)).Select(w => w.Exe), StringComparer.OrdinalIgnoreCase); string self = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
        if (mine.Count > 0) foreach (var w in DockBar.OpenWindows()) if (!mine.Contains(w.Value) && !string.Equals(w.Value, self, StringComparison.OrdinalIgnoreCase) && !Native.IsIconic(w.Key)) { Native.Minimize(w.Key); away.Add(w.Key); }
        Halo.Flash(true); if (mine.Count > 0) Workspaces.Open(Space(name)); else Osd.Show("\uE945", name, -1);
    }
    // back to the settings, the wallpaper and the windows from before the first mode. What the mode opened stays open
    public static void Off(bool say = true)
    {
        if (On == "") return; var o = All.FirstOrDefault(x => x.Name == Before); string was = On; Settings.Set("mode.now", ""); if (o != null) { Wear(o); All.Remove(o); Keep(); }
        foreach (var w in away) if (Native.IsWindowVisible(w) && Native.IsIconic(w)) Native.Restore(w); away.Clear(); if (say) Osd.Show("\uE945", was + " is off", -1);
    }
    public static void Ready(int n) { Off(false); Mode.Pick(n); Halo.Flash(true); Osd.Show("\uE945", Mode.Names[n], -1); }

    // "gaming mode", "battery saver mode", "mode off"
    public static IEnumerable<Orders.Order> Say(string q)
    {
        if (Regex.IsMatch(q, "^(modes|my modes)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE945", Text = "Modes", Kind = "Apps, wallpaper and look in one click", Act = () => App.Open(new ModesPanel()) };
        if (On != "" && Regex.IsMatch(q, "^(mode off|(turn|switch) off (the )?mode|(turn|switch) (the )?mode off)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE945", Text = "Turn off " + On, Kind = "Back to how it was", Act = () => Off() };
        var m = Regex.Match(q, "^(?:(?:switch|change|go) to |turn on |start )?(?:the |my )?(.+?) mode(?: on)?$", RegexOptions.IgnoreCase); if (!m.Success) yield break; string name = m.Groups[1].Value;
        var o = Mine.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.CurrentCultureIgnoreCase)); if (o != null) { yield return new Orders.Order { Glyph = "\uE945", Text = o.Name + " mode", Kind = "Its apps, wallpaper and look", Act = () => Go(o.Name) }; yield break; }
        int n = Array.FindIndex(Mode.Names, 0, 3, x => x.Equals(name, StringComparison.OrdinalIgnoreCase)); if (n >= 0) yield return new Orders.Order { Glyph = "\uE945", Text = Mode.Names[n] + " mode", Kind = Mode.Short[n], Act = () => Ready(n) };
    }
    internal static string Within(Own o)   // what the card says: the apps, then the look
    {
        var apps = Workspaces.Of(Space(o.Name)).Select(w => w.Exe).Distinct(StringComparer.OrdinalIgnoreCase).Select(e => AppId.IsKey(e) ? null : NameOf(e)).Where(n => n != null).Distinct().ToList();
        return (apps.Count == 0 ? "No apps" : string.Join(", ", apps.Take(3)) + (apps.Count > 3 ? " +" + (apps.Count - 3) : "")) + "\n" + Back(o);
    }
    static string NameOf(string exe) { try { string d = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).FileDescription; return string.IsNullOrWhiteSpace(d) ? Path.GetFileNameWithoutExtension(exe) : d.Trim(); } catch (Exception) { return Path.GetFileNameWithoutExtension(exe); } }
    static string V(Own o, string key, string def) { string v; return o.Has.TryGetValue(key, out v) && v != "" ? v : def; }
    static string Back(Own o) { int w = Array.IndexOf(Scene.Worlds, V(o, "wallpaper.world", "")); int s = Array.IndexOf(Notch.Styles, V(o, "notch.style", "classic")); return (V(o, "live.on", "0") == "1" && V(o, "live.video", "") != "" ? "Live video" : w > 0 ? Scene.WorldNames[w] : "Your photo") + ", " + (s < 0 ? "theme" : Notch.StyleNames[s]); }
    internal static UIElement Picture(Own o)
    {
        string world = V(o, "wallpaper.world", ""), film = V(o, "live.video", ""), pic = Path.Combine(Pics, o.Pic); ImageSource i = null;
        try { if (V(o, "live.on", "0") == "1" && film != "" && File.Exists(film)) i = ShellIcon.Get(film, 360); else if (Array.IndexOf(Scene.Worlds, world) > 1) return Set.Thumb("world-" + world); else if (o.Pic.Length > 0 && File.Exists(pic)) i = Set.Load(pic, 360); } catch (Exception e) { App.Log("mode picture: " + e.Message); }
        return i == null ? (UIElement)Set.Screen() : new Image { Source = i, Stretch = Stretch.UniformToFill };
    }

    internal static void Test(Action<string, bool> check)
    {
        var o = new Own { Name = "School", Pic = "1.jpg" }; o.Has["live.on"] = "1"; o.Has["notch.style"] = "tide"; var r = Read(Write(o)); check("modes: kept and read back, other settings and foreign paths are not taken", r.Name == "School" && r.Pic == "1.jpg" && r.Has.Count == 2 && r.Has["notch.style"] == "tide" && Read("A\t..\\x.jpg\tphone.token=1\tlive.on=0").Pic == "" && !Read("A\t\tphone.token=1").Has.ContainsKey("phone.token") && Read("nothing") == null);
        var s = new Dictionary<string, string> { { "live.on", "0" }, { "accent.custom", "#FF0000" }, { "notch.style", "tide" }, { "phone.on", "1" } }; var l = Change(s, o); var to = Enumerable.Range(0, l.Count / 2).ToDictionary(i => (string)l[2 * i], i => (string)l[2 * i + 1]);
        check("modes: only what differs is written, and what a mode does not name goes back", to.Count == 2 && to["live.on"] == "1" && to["accent.custom"] == ""); check("modes: names are short and clean", Clean(" a\tb ") == "a b" && Clean(new string('x', 50)).Length == 20);
        string was = Settings.Get("accent.custom", ""), now = Settings.Get("mode.now", ""); if (now == "") { string e = Save("Self test"); Settings.Set("accent.custom", was == "#123456" ? "#654321" : "#123456"); bool on = e == "" && On == "Self test"; Remove("Self test"); check("modes: removing the one that is on brings back how it was before", on && On == "" && Settings.Get("accent.custom", "") == was && !All.Any(x => x.Name == Before || x.Name == "Self test")); Settings.Set("accent.custom", was); }
        check("modes: by voice or in the search", Say("battery saver mode").Count() == 1 && Say("switch to normal mode").Count() == 1 && Say("dark mode").Count() == 0 && Say("modes").Count() == 1 && Say("modern").Count() == 0);
    }
}

class ModesPanel : DropPanel
{
    readonly WrapPanel grid = new WrapPanel { Margin = new Thickness(0, 0, -10, 0) }; readonly ContentControl foot = new ContentControl { Focusable = false, Margin = new Thickness(0, 4, 0, 0) }; const double W = 172, H = 148;
    public ModesPanel() : base(4 * (W + 10) + 40) { Title = "Modes"; Body.Children.Add(Kit.Title("Modes")); Body.Children.Add(grid); Body.Children.Add(foot); Fill(); }
    void Fill()
    {
        grid.Children.Clear(); string on = Modes.On; int now = on == "" ? Mode.Now : -1;
        for (int i = 0; i < (now == 3 || Settings.Get("mode.own", "") != "" ? 4 : 3); i++) { int n = i; grid.Children.Add(Card(Mode.Names[n], Mode.Short[n], Mode.Picture(n), now == n, () => Leave(() => Modes.Ready(n)), null)); }
        foreach (var m in Modes.Mine.ToList()) { var o = m; var tools = new DockPanel { LastChildFill = false }; var again = Small("Save again", () => { string e = Modes.Save(o.Name); Fill(); Tell(e == "" ? o.Name + " is saved as your desktop is now" : e); }); tools.Children.Add(again); var pen = UI.IconButton("\uE70F", 12, () => Edit(o.Name), "Rename or remove"); DockPanel.SetDock(pen, Dock.Right); tools.Children.Add(pen); grid.Children.Add(Card(o.Name, Modes.Within(o), Modes.Picture(o), on == o.Name, () => Leave(() => Modes.Go(o.Name)), tools)); }
        if (Modes.Mine.Count() < Modes.Most) grid.Children.Add(New()); State(on == "" ? Mode.Names[now] : on, on != "");
    }
    void Leave(Action then) { Close(); App.UI.BeginInvoke(then, System.Windows.Threading.DispatcherPriority.Background); }   // the panel first: its windows would come up behind it
    static FrameworkElement Small(string text, Action click) { var t = UI.Text(text, 11.5, Brushes.White, FontWeights.SemiBold); t.Margin = new Thickness(10, 5, 10, 5); var b = UI.Clickable(t, 9, click, null); b.Background = Mat.S(Color.FromArgb(0x3C, 255, 255, 255)); return b; }
    FrameworkElement Card(string name, string says, UIElement picture, bool on, Action pick, FrameworkElement tools)
    {
        var zoom = new ScaleTransform(1, 1); var pic = new Border { Child = picture, RenderTransform = zoom, RenderTransformOrigin = new Point(.5, .5), IsHitTestVisible = true }; var shade = new Border { IsHitTestVisible = false, Background = new LinearGradientBrush(Color.FromArgb(0xA0, 8, 9, 14), Color.FromArgb(0x24, 8, 9, 14), 90) };
        var t = UI.Text(name, 16, Brushes.White, FontWeights.Bold); var s = UI.Text(says, 11.5, Mat.S(Color.FromArgb(0xE6, 255, 255, 255)), FontWeights.Normal); s.TextWrapping = TextWrapping.Wrap; s.Margin = new Thickness(0, 3, 0, 0); s.MaxHeight = tools == null ? 84 : 50;
        var words = new StackPanel { Margin = new Thickness(13, 11, 10, 0), IsHitTestVisible = false, Children = { t, s } }; var all = new Grid { Width = W - 6, Height = H - 6, Clip = new RectangleGeometry(new Rect(0, 0, W - 6, H - 6), 15, 15), Children = { pic, shade, words } }; if (tools != null) { tools.VerticalAlignment = VerticalAlignment.Bottom; tools.Margin = new Thickness(9, 0, 7, 8); all.Children.Add(tools); }
        var size = new ScaleTransform(1, 1); var b = new Tap { Width = W, Height = H, Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Padding = new Thickness(1), BorderBrush = on ? UI.Accent : Mat.S(Color.FromArgb(0x24, 255, 255, 255)), Child = all, RenderTransform = size, RenderTransformOrigin = new Point(.5, .5), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        System.Windows.Automation.AutomationProperties.SetName(b, name + (on ? ", on" : "")); Set.Keys(b, 18, pick, () => on); Hover(b, size, zoom); return b;
    }
    static void Hover(FrameworkElement b, ScaleTransform size, ScaleTransform zoom)
    {
        if (!Motions.Full) return; var ease = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut }; Action<ScaleTransform, double, int> go = (z, k, ms) => { var a = new DoubleAnimation(k, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease }; z.BeginAnimation(ScaleTransform.ScaleXProperty, a); z.BeginAnimation(ScaleTransform.ScaleYProperty, a); };
        b.MouseEnter += (s, e) => { go(size, 1.035, 260); if (zoom != null) go(zoom, 1.09, 420); }; b.MouseLeave += (s, e) => { go(size, 1, 220); if (zoom != null) go(zoom, 1, 300); }; b.PreviewMouseLeftButtonDown += (s, e) => go(size, .95, 110); b.PreviewMouseLeftButtonUp += (s, e) => go(size, 1.035, 260);
    }
    FrameworkElement New()
    {
        var plus = UI.Glyph("\uE710", 20, UI.White); plus.HorizontalAlignment = HorizontalAlignment.Center; var t = UI.Text("New mode", 13.5, UI.White, FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 9, 0, 3); var s = UI.Text("Your apps, wallpaper and look", 11, UI.Grey, FontWeights.Normal); s.TextAlignment = TextAlignment.Center; s.TextWrapping = TextWrapping.Wrap; s.Margin = new Thickness(14, 0, 14, 0);
        var edge = new System.Windows.Shapes.Rectangle { RadiusX = 17, RadiusY = 17, Stroke = UI.Grey, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 4 }, IsHitTestVisible = false }; var size = new ScaleTransform(1, 1);
        var b = new Tap { Width = W, Height = H, Margin = new Thickness(0, 0, 10, 10), CornerRadius = new CornerRadius(18), Background = Brushes.Transparent, Cursor = Cursors.Hand, RenderTransform = size, RenderTransformOrigin = new Point(.5, .5), Child = new Grid { Children = { edge, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { plus, t, s } } } } }; System.Windows.Automation.AutomationProperties.SetName(b, "New mode"); Set.Keys(b, 18, () => Name("", "Open the apps it needs and set your wallpaper first. It keeps them as they are now.", new[] { "School", "Gaming", "Work", "Chill" }, Made), null); Hover(b, size, null); return b;
    }
    void Made(string n) { string e = Modes.Save(n); if (e != "") { Tell(e); return; } Fill(); Tell(Modes.Clean(n) + " is saved and on"); }
    void Edit(string name)
    {
        Name(name, null, new string[0], n => { Modes.Rename(name, n); Fill(); }); bool sure = false; Border del = null; del = Kit.Pill("Remove", () => { if (!sure) { sure = true; ((TextBlock)del.Child).Text = "Remove " + name + "?"; return; } Modes.Remove(name); Fill(); }); ((StackPanel)foot.Content).Children.OfType<DockPanel>().First().Children.Insert(0, del); DockPanel.SetDock(del, Dock.Right);
    }
    void Name(string had, string says, string[] ideas, Action<string> done)
    {
        var box = Kit.Input("A name"); box.Text = had; box.MaxLength = 20; box.Width = 200; box.HorizontalAlignment = HorizontalAlignment.Left; Action go = () => done(box.Text); box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; go(); } }; var row = new DockPanel { LastChildFill = false }; var ok = Kit.Pill("Save", go); ok.Background = UI.Accent; ((TextBlock)ok.Child).Foreground = UI.OnAccent; ok.Margin = new Thickness(8, 0, 14, 0); row.Children.Add(box); row.Children.Add(ok); foreach (string i in ideas.Where(x => !Modes.Mine.Any(o => o.Name == x))) { string n = i; var p = Kit.Pill(n, () => { box.Text = n; box.CaretIndex = n.Length; box.Focus(); }); p.Margin = new Thickness(0, 0, 6, 0); row.Children.Add(p); }
        var all = new StackPanel { Children = { row } }; if (says != null) { var t = UI.Text(says, 12, UI.Grey, FontWeights.Normal); t.Margin = new Thickness(2, 9, 0, 0); all.Children.Add(t); } foot.Content = all; Dispatcher.BeginInvoke(new Action(() => { box.Focus(); box.SelectAll(); }), System.Windows.Threading.DispatcherPriority.Input);
    }
    void Tell(string s) { State(null, Modes.On != ""); ((TextBlock)((DockPanel)foot.Content).Children[((DockPanel)foot.Content).Children.Count - 1]).Text = s; }
    void State(string name, bool own)
    {
        var d = new DockPanel { MinHeight = 32 }; if (own) { var off = Kit.Pill("Turn off", () => Leave(() => Modes.Off())); off.Margin = new Thickness(0); off.ToolTip = "Back to how it was before"; DockPanel.SetDock(off, Dock.Right); d.Children.Add(off); } var t = UI.Text((name ?? "") + " is on", 12.5, UI.Grey, FontWeights.Normal); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(2, 0, 0, 0); d.Children.Add(t); foot.Content = d;
    }
}
