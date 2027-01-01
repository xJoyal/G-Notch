using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

// For slow PCs: the same G-Notch with less going on. Found out by itself, or chosen in Settings > Appearance > Movement.
// Things fade instead of springing, the desktop's music moves half as often, and the seasons stay away unless you pick one.
static class LightMode
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DISPLAY { public int Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Says; public int Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id, Key; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint n, ref DISPLAY d, uint flags);
    public static readonly string[] Names = { "By itself", "On", "Off" }; public static int Choice { get { return (int)Settings.Num("light.mode", 0, 0, 2); } }
    static readonly double gb = Math.Round(new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory / 1073741824.0); static readonly bool drawn = Drawn(), weak = Weak(Environment.ProcessorCount, gb, drawn), plain = Array.Exists(Environment.GetCommandLineArgs(), a => a == "--selftest" || a == "--render");
    static bool on; static void Read() { on = Choice == 1 || Choice == 0 && weak && !plain; less = Less; calm = Calm; } static LightMode() { Read(); Settings.Changed += Read; } public static bool On { get { return on || less && cell; } }   // kept: asked many times a second
    // on battery as you choose: everything as with the charger, or as little movement as in light mode
    static volatile bool less; public static bool Less { get { return Settings.Bool("battery.less", false); } }
    // or, unless you chose otherwise, everything still moves, with fewer pictures a second
    static volatile bool calm; public static bool Calm { get { return Settings.Bool("battery.calm", true); } } public static bool Low { get { return calm && cell && !On; } }
    static volatile bool cell, crowd; public static bool Saving { get { return !On && (Aside || Low); } }
    // fewer pictures a second while other programs need the processor, a render or a game that loads: G-Notch steps aside, and comes back when there is room again
    public static bool Aside { get { return crowd && Settings.Bool("light.crowd", true); } }
    internal class Crowd { int over, under; public bool On; public bool Hear(double part) { over = part >= .8 ? over + 1 : 0; under = part < .6 ? under + 1 : 0; if (over >= 3) On = true; else if (under >= 3) On = false; return On; } }   // three looks in a row, five seconds apart
    // nobody at the PC for two minutes, and no music: half the pictures on the desktop. Back at once when somebody comes
    static volatile bool gone; internal static bool Left(double idle, bool music) { return idle >= 120 && !music; }
    static void Gone() { bool now = Left(Native.IdleSeconds(), Media.Playing); if (now == gone) return; gone = now; App.UI.BeginInvoke(new Action(Tell)); }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user); static long idle_, all_; static System.Threading.Timer look_; static readonly Crowd ear = new Crowd();
    static void Hear() { long i, k, u; if (!GetSystemTimes(out i, out k, out u)) return; long all = k + u, d = all - all_, rest = i - idle_; bool first = all_ == 0; all_ = all; idle_ = i; if (first || d <= 0) return; bool now = ear.Hear(1 - (double)rest / d); if (now == crowd) return; crowd = now; App.UI.BeginInvoke(new Action(Tell)); }   // the kernel's time holds the idle time
    public static void Start() { Cell(); look_ = new System.Threading.Timer(x => { Hear(); Gone(); bool was = cell; Cell(); if (was != cell) App.UI.BeginInvoke(new Action(Tell)); }, null, 5000, 5000); Microsoft.Win32.SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode != Microsoft.Win32.PowerModes.StatusChange) return; Cell(); App.UI.BeginInvoke(new Action(Tell)); }; Settings.Changed += Tell; Untouched.Woke += Gone; Tell(); }
    static int told = 26; static bool toldLow; static void Tell() { if (told == Now && toldLow == Low) return; told = Now; toldLow = Low; Scene.Paced(); Pointer.Fit(false); }
    public static bool Sparing { get { return less && cell; } }   // on battery, and you chose less
    internal static void Pretend(bool? battery) { Read(); if (battery == null) Cell(); else cell = battery.Value; }
    [StructLayout(LayoutKind.Sequential)] struct POWER { public byte Line, Flag, Percent, Saver; public int Left, Full; } [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);
    static void Cell() { POWER p; cell = GetSystemPowerStatus(out p) && (p.Line == 0 || p.Saver == 1); }   // without the charger, or Windows' battery saver is on
    // the milliseconds between two pictures on the desktop
    internal static int Pace(bool light, bool saving, bool strong) { return light ? 59 : saving ? 42 : strong ? 11 : 26; } public static int Now { get { return Pace(On || gone, Saving, Strong && !cell); } }   // 11: every picture of a 60 Hz screen, every second one of 144 Hz, plugged in only
    // drawn: Windows has no driver for a graphics chip, so the processor paints the whole screen
    internal static bool Weak(int cores, double gb, bool drawn) { return cores <= 4 || gb > 0 && gb < 7 || drawn; }
    // a graphics chip with its driver, processor and memory to spare: more pictures, and the panels you use wait ready
    internal static bool Able(int cores, double gb, bool drawn) { return cores >= 8 && gb >= 12 && !drawn; } static readonly bool able = Able(Environment.ProcessorCount, gb, drawn) && !plain;
    public static bool Strong { get { return able && !on; } }
    // the desktop shows one picture of the wallpaper you chose, and the web engine that drew it is closed. Not for light mode on battery: that comes and goes
    public static bool Still { get { return on && !Settings.Bool("light.moves", false); } }
    static bool Drawn() { bool any = false, real = false; for (uint i = 0; i < 16; i++) { var d = new DISPLAY(); d.Size = Marshal.SizeOf(typeof(DISPLAY)); if (!EnumDisplayDevices(null, i, ref d, 0)) break; if ((d.Flags & 1) == 0) continue; any = true; real |= !Basic(d.Says); } return any && !real; }
    internal static bool Basic(string name) { return Regex.IsMatch(name ?? "", "Basic (Display|Render)|Standard VGA", RegexOptions.IgnoreCase); }
    public static string Says { get { return "This PC has " + Environment.ProcessorCount + " processor threads and " + gb + " GB" + (drawn ? ", and no driver for a graphics chip" : "") + (weak ? ". Lighter is better here." : Strong ? ". It has room for the smoothest pictures." : ". It doesn't need this."); } }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^((less|full) animations? on battery|battery (animations?|effects|mode)|animations? on battery)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uE83F", Text = Less ? "Full animation on battery" : "Less animation on battery", Kind = Less ? "No restrictions without the charger" : "Plain fades and no snow without the charger", Act = () => { bool to = !Less; Settings.Set("battery.less", to); Osd.Show("\uE83F", to ? "Less animation on battery" : "Full animation on battery", -1); } }; if (Regex.IsMatch(q, "^(light mode|lite mode|low spec|slow pc|performance mode)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uEC0A", Text = On ? "Everything moving again" : "Less going on, for a slow PC", Kind = "Light mode", Act = () => { bool to = !On; Settings.Set("light.mode", to ? 1 : 2); Osd.Show("\uEC0A", to ? "Light mode on" : "Light mode off", -1); } }; }
}
