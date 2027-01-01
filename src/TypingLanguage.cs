using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Threading;

// Says which typing language is on when it changes. It looks once a second, and when a key that can switch it (Win, Alt, Ctrl) is let go; other keys are not looked at.
// Windows' shell messages would say it too, but they also come for every new window title: 17 a second with a terminal at work.
// shortcut: two layouts of one language (US and Dvorak) show the same name; read the layout's own name from the registry if someone uses such a pair
static class TypingLanguage
{
    [StructLayout(LayoutKind.Sequential)] struct GUITHREAD { public int size, flags; public IntPtr active, focus, capture, menu, move, caret; public Native.RECT at; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUITHREAD g);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int n, IntPtr[] list);
    static readonly DispatcherTimer soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };   // the window takes over the language a moment later
    static bool hears; static long last;

    static bool On { get { return Settings.Enabled && Settings.Bool("lang.on", true); } }
    public static void Start() { soon.Tick += (s, e) => { soon.Stop(); Look(); }; Sync(); Settings.Changed += Sync; }
    static void Sync()
    {
        if (On == hears) return; hears = On; last = 0; if (hears) Look(); else soon.Stop();
    }
    internal static bool Switches(int vk) { return vk == 0x5B || vk == 0x5C || vk >= 0xA2 && vk <= 0xA5; }   // Win, Ctrl, Alt
    public static void Key(int vk, bool down) { if (hears && !down && Switches(vk)) { soon.Stop(); soon.Start(); } }
    public static void Look()
    {
        if (!hears || GetKeyboardLayoutList(0, null) < 2) return; IntPtr w = Native.GetForegroundWindow(); if (w == IntPtr.Zero) return;
        var g = new GUITHREAD(); g.size = Marshal.SizeOf(typeof(GUITHREAD)); if (GetGUIThreadInfo(0, ref g) && g.focus != IntPtr.Zero) w = g.focus;   // a Store app types in a window inside its frame
        uint pid; long now = GetKeyboardLayout(Native.GetWindowThreadProcessId(w, out pid)).ToInt64(); if (now == 0 || now == last) return; bool first = last == 0; last = now; if (!first) Show(now); else { string s = Says((int)(now & 0xFFFF)); if (s != null) shown = s.Substring(0, s.IndexOf(' ')); }
    }
    internal static void Show(long layout) { string s = Says((int)(layout & 0xFFFF)); if (s == null) return; int cut = s.IndexOf(" \u00B7 "); string code = s.Substring(0, cut); Osd.Play(new LanguageKey(shown, code, s.Substring(cut + 3)), 2400); shown = code; }
    static string shown;   // the letters the key shows now
    internal static string Says(int language)
    {
        try { var c = CultureInfo.GetCultureInfo(language); return c.ThreeLetterISOLanguageName.ToUpperInvariant() + " \u00B7 " + c.DisplayName; } catch (ArgumentException) { return null; }   // a language Windows has no number for
    }
}
