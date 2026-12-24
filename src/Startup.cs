using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

// What starts together with Windows, with a switch for each. A switch writes the same mark as Task Manager's own list does: the entry stays where it is, and nothing is removed.
class StartupPanel : DropPanel
{
    const string Base = @"Software\Microsoft\Windows\CurrentVersion\";
    internal class Item { public string Key, Name, Path; public bool On, Folder, Locked; }   // Locked: for everybody on this PC, only an administrator changes it
    // the program in a command line, with or without quotes
    internal static string Program(string command) { string s = Environment.ExpandEnvironmentVariables((command ?? "").Trim()); var m = Regex.Match(s, "^\"([^\"]+)\"|^(.+?\\.exe)(?=\\s|$)", RegexOptions.IgnoreCase); return m.Success ? (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value) : s; }
    // Windows' mark: an even first number is on, an odd one is off; no mark is on
    internal static bool Allowed(byte[] mark) { return mark == null || mark.Length == 0 || mark[0] % 2 == 0; }
    internal static byte[] Mark(bool on, DateTime now) { var b = new byte[12]; b[0] = (byte)(on ? 2 : 3); if (!on) BitConverter.GetBytes(now.ToFileTimeUtc()).CopyTo(b, 4); return b; }
    static string Name(string path, string other) { try { string d = File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).FileDescription : null; if (!string.IsNullOrWhiteSpace(d) && d.Length < 40 && !Regex.IsMatch(System.IO.Path.GetFileName(path), "^(cmd|powershell|rundll32|wscript|update)\\.exe$", RegexOptions.IgnoreCase)) return d.Trim(); } catch (Exception) { } return other; }
    static IEnumerable<Item> Keys(RegistryKey root, string at, bool locked)
    {
        using (var run = root.OpenSubKey(at + "Run")) using (var marks = root.OpenSubKey(at + @"Explorer\StartupApproved\Run")) { if (run == null) yield break; foreach (string n in run.GetValueNames().Where(x => x.Length > 0)) { string p = Program(run.GetValue(n) as string); yield return new Item { Key = n, Path = p, Name = Name(p, n), On = Allowed(marks == null ? null : marks.GetValue(n) as byte[]), Locked = locked }; } }
    }
    internal static List<Item> All(string at, string folder)
    {
        var l = Keys(Registry.CurrentUser, at, false).ToList(); if (at == Base) using (var all = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) l.AddRange(Keys(all, at, true).ToList());
        using (var marks = Registry.CurrentUser.OpenSubKey(at + @"Explorer\StartupApproved\StartupFolder")) if (Directory.Exists(folder)) foreach (string f in Directory.GetFiles(folder).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase))) { string n = System.IO.Path.GetFileName(f); l.Add(new Item { Key = n, Path = f, Name = System.IO.Path.GetFileNameWithoutExtension(f), Folder = true, On = Allowed(marks == null ? null : marks.GetValue(n) as byte[]) }); }
        return l.OrderBy(i => i.Locked).ThenByDescending(i => i.On).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    internal static void Turn(string at, Item i, bool on) { if (i.Locked) return; using (var k = Registry.CurrentUser.CreateSubKey(at + @"Explorer\StartupApproved\" + (i.Folder ? "StartupFolder" : "Run"))) k.SetValue(i.Key, Mark(on, DateTime.UtcNow), RegistryValueKind.Binary); i.On = on; }

    readonly TextBlock says = UI.Text("", 12.5, UI.Grey, FontWeights.Normal); List<Item> items;
    public StartupPanel(List<Item> made = null) : base(440)
    {
        Title = "Startup apps"; Body.Children.Add(Kit.Title("Starts with Windows")); says.TextWrapping = TextWrapping.Wrap; says.TextTrimming = TextTrimming.None; says.Margin = new Thickness(4, 0, 4, 10); Body.Children.Add(says); var rows = new StackPanel(); try { items = made ?? All(Base, Environment.GetFolderPath(Environment.SpecialFolder.Startup)); } catch (Exception e) { items = new List<Item>(); App.Log("startup apps: " + e.Message); }
        var use = Used(); foreach (var i in items) rows.Children.Add(Row(i, use)); Body.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 400, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); Tell();
        var more = UI.Text("Store apps and the rest are in Windows' own list", 12, UI.Accent, FontWeights.SemiBold); more.Margin = new Thickness(6, 6, 6, 6); var link = UI.Clickable(more, 10, () => { Leave(); WinTools.Page("startupapps"); }, null); link.HorizontalAlignment = HorizontalAlignment.Left; link.Margin = new Thickness(0, 8, 0, 0); Body.Children.Add(link);
    }
    void Tell() { int on = items.Count(i => i.On); says.Text = items.Count == 0 ? "Nothing here starts by itself." : on + (on == 1 ? " app starts" : " apps start") + " when you sign in. Fewer make the PC ready sooner. You can still open an app that is off, and change it back any time."; }
    static Dictionary<string, long> Used() { var d = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); foreach (var p in Process.GetProcesses()) using (p) { long v; d.TryGetValue(p.ProcessName, out v); try { d[p.ProcessName] = v + p.PrivateMemorySize64; } catch (Exception) { } } return d; }
    FrameworkElement Row(Item i, Dictionary<string, long> use)
    {
        var d = new DockPanel { Margin = new Thickness(10, 8, 10, 8) }; var face = new Image { Width = 30, Height = 30, Source = File.Exists(i.Path) ? ShellIcon.Get(i.Path, 48) : null, Margin = new Thickness(0, 0, 12, 0), Opacity = i.On ? 1 : .4 }; DockPanel.SetDock(face, Dock.Left); d.Children.Add(face);
        if (i.Locked) { var l = UI.Text(i.On ? "On for everybody" : "Off for everybody", 12, UI.Grey, FontWeights.Normal); l.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(l, Dock.Right); d.Children.Add(l); }
        else { var s = Set.Switch(i.On, on => { try { Turn(Base, i, on); } catch (Exception e) { App.Log("startup apps: " + e.Message); Osd.Show("\uE783", "Windows didn't allow it", -1); } UI.Animate(face, OpacityProperty, i.On ? 1 : .4, 260); Tell(); }); s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(10, 0, 0, 0); System.Windows.Automation.AutomationProperties.SetName(s, i.Name); DockPanel.SetDock(s, Dock.Right); d.Children.Add(s); }
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var n = UI.Text(i.Name, 14, UI.White, FontWeights.SemiBold); n.TextTrimming = TextTrimming.CharacterEllipsis; t.Children.Add(n); long mem; bool runs = use.TryGetValue(System.IO.Path.GetFileNameWithoutExtension(i.Path), out mem) && !i.Folder; t.Children.Add(UI.Text(runs ? "Runs now, " + Math.Round(mem / 1048576.0) + " MB" : i.Folder || File.Exists(i.Path) ? "Not running now" : "Its program is gone", 12, UI.Grey, FontWeights.Normal)); d.Children.Add(t);
        return new Border { CornerRadius = new CornerRadius(14), Background = UI.Tile, Margin = new Thickness(0, 0, 0, 6), Child = d };
    }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(start-?up( apps?| programs?)?|autostart|starts? with windows|boot apps?)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE7E8", Text = "Apps that start with Windows", Kind = "Switch off the ones you don't need", Act = () => App.Open(new StartupPanel()) }; }
    internal static List<Item> Sample() { string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows); return new List<Item> { new Item { Name = "Chat", Path = w + @"\explorer.exe", On = true }, new Item { Name = "Notes", Path = w + @"\notepad.exe", On = false }, new Item { Name = "Old updater", Path = @"C:\gone.exe", On = true }, new Item { Name = "Sound driver", Path = w + @"\regedit.exe", On = true, Locked = true } }; }

    internal static void Test(Action<string, bool> check, string dir)
    {
        const string at = @"Software\G-Notch-test\"; string folder = System.IO.Path.Combine(dir, "startup"); Directory.CreateDirectory(folder); File.WriteAllText(System.IO.Path.Combine(folder, "Mine.lnk"), "");
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(at + "Run")) { k.SetValue("One", "\"C:\\Some App\\one.exe\" --hidden"); k.SetValue("Two", @"C:\Two Words\two.exe -x"); } var l = All(at, folder); bool all = l.Count == 3 && l.All(i => i.On && !i.Locked); var one = l.First(i => i.Key == "One"); Turn(at, one, false); Turn(at, l.First(i => i.Folder), false); l = All(at, folder); bool off = l.Count(i => !i.On) == 2 && l.First(i => i.Key == "Two").On; Turn(at, one, true);
            string left; using (var k = Registry.CurrentUser.OpenSubKey(at + "Run")) left = k.GetValue("One") as string; check("startup apps: off and on again like in Task Manager, the entry itself stays", all && off && All(at, folder).First(i => i.Key == "One").On && left == "\"C:\\Some App\\one.exe\" --hidden" && File.Exists(System.IO.Path.Combine(folder, "Mine.lnk")));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(at.TrimEnd('\\'), false); }
        check("startup apps: finds the program in the command", Program("\"C:\\A b\\c.exe\" /x") == @"C:\A b\c.exe" && Program(@"C:\A b\c.exe /x") == @"C:\A b\c.exe" && Program("") == "" && !Allowed(new byte[] { 3, 0 }) && !Allowed(new byte[] { 7 }) && Allowed(new byte[] { 6 }) && Allowed(null) && Mark(false, DateTime.UtcNow).Length == 12);
    }
}
