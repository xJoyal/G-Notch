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
    static bool on; static LightMode() { Action look = () => on = Choice == 1 || Choice == 0 && weak && !plain; look(); Settings.Changed += look; } public static bool On { get { return on; } }   // kept: asked many times a second
    // on battery everything keeps moving, only with fewer pictures a second: what the eye hardly misses, the battery does not have to give
    static volatile bool cell; public static bool Saving { get { return !On && cell && Settings.Bool("light.battery", true); } }
    public static void Start() { Cell(); Microsoft.Win32.SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode != Microsoft.Win32.PowerModes.StatusChange) return; Cell(); App.UI.BeginInvoke(new Action(Tell)); }; Settings.Changed += Tell; Tell(); }
    static int told = 26; static void Tell() { if (told == Now) return; told = Now; Scene.Paced(); }
    static void Cell() { cell = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline; }
    // the milliseconds between two pictures on the desktop
    internal static int Pace(bool light, bool saving) { return light ? 59 : saving ? 42 : 26; } public static int Now { get { return Pace(On, Saving); } }
    // drawn: Windows has no driver for a graphics chip, so the processor paints the whole screen
    internal static bool Weak(int cores, double gb, bool drawn) { return cores <= 4 || gb > 0 && gb < 7 || drawn; }
    static bool Drawn() { bool any = false, real = false; for (uint i = 0; i < 16; i++) { var d = new DISPLAY(); d.Size = Marshal.SizeOf(typeof(DISPLAY)); if (!EnumDisplayDevices(null, i, ref d, 0)) break; if ((d.Flags & 1) == 0) continue; any = true; real |= !Basic(d.Says); } return any && !real; }
    internal static bool Basic(string name) { return Regex.IsMatch(name ?? "", "Basic (Display|Render)|Standard VGA", RegexOptions.IgnoreCase); }
    public static string Says { get { return "This PC has " + Environment.ProcessorCount + " processor threads and " + gb + " GB" + (drawn ? ", and no driver for a graphics chip" : "") + (weak ? ". Lighter is better here." : ". It doesn't need this."); } }
    public static IEnumerable<Orders.Order> Say(string q) { if (Regex.IsMatch(q, "^(light mode|lite mode|low spec|slow pc|performance mode)$", RegexOptions.IgnoreCase)) yield return new Orders.Order { Glyph = "\uEC0A", Text = On ? "Everything moving again" : "Less going on, for a slow PC", Kind = "Light mode", Act = () => { bool to = !On; Settings.Set("light.mode", to ? 1 : 2); Osd.Show("\uEC0A", to ? "Light mode on" : "Light mode off", -1); } }; }
}
