using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using UIA = System.Windows.Automation;

// Hands-free works like somebody who sits at the PC: the cursor travels to what it clicks, apps come out of the Start menu, text appears letter by letter.
// Your own hand comes first: touch the mouse or a key and it lets go until you have been still for two seconds. Everything here waits, so never on the UI thread.
static class Person
{
    public static bool On { get { return HeyNotch.HandsFree || Try_; } }
    internal static bool Try_;   // for the tests
    static volatile bool halt; static volatile int busy; static POINT mine; static long touched;
    public static bool Busy { get { return busy > 0; } }
    // "clear that", "stop": what it is writing ends at once
    public static void Halt() { if (busy > 0) halt = true; }
    public static bool Halted { get { return halt; } }
    // from the keyboard hook: a key that you pressed yourself
    public static void Touch() { if (busy > 0) Interlocked.Exchange(ref touched, DateTime.UtcNow.Ticks); }
    internal const string Wall = "Windows lets me do nothing in a window of the administrator";
    static bool Walled(IntPtr w) { uint pid; return w != IntPtr.Zero && Native.GetWindowThreadProcessId(w, out pid) != 0 && AltDrag.Above(pid); }
    internal const string Told = "the user told it to stop"; const int Still = 2000;

    // one thing after another, with the mouse where it is now. null: done, or what went wrong
    internal static string Do(Func<string> what) { if (Soak.On) return null; if (busy == 0) { halt = false; GetCursorPos(out mine); Interlocked.Exchange(ref touched, 0); } busy++; try { return what(); } catch (UIA.ElementNotAvailableException) { return "it is gone"; } finally { busy--; } }
    // false: told to stop. Waits while you use the mouse or the keyboard yourself
    static bool Free()
    {
        POINT p; GetCursorPos(out p); if (Math.Abs(p.X - mine.X) + Math.Abs(p.Y - mine.Y) > 6) Interlocked.Exchange(ref touched, DateTime.UtcNow.Ticks); if (Interlocked.Read(ref touched) == 0) return !halt; App.Log("person: you took over, it waits"); mine = p;
        while (!halt) { Thread.Sleep(50); GetCursorPos(out p); if (p.X != mine.X || p.Y != mine.Y) { mine = p; Interlocked.Exchange(ref touched, DateTime.UtcNow.Ticks); } if (DateTime.UtcNow.Ticks - Interlocked.Read(ref touched) > Still * TimeSpan.TicksPerMillisecond) { Interlocked.Exchange(ref touched, 0); return true; } } return false;
    }
    static bool Wait(int ms) { for (int i = 0; i < ms; i += 20) { Thread.Sleep(20); if (!Free()) return false; } return true; }

    // where the cursor is after a part of its way: quick in the middle, soft at both ends, and a little bent, as from a wrist
    internal static Point Way(Point a, Point b, double t) { double k = t * t * t * (t * (t * 6 - 15) + 10), bend = Math.Sin(Math.PI * k) * .06; return new Point(a.X + (b.X - a.X) * k - (b.Y - a.Y) * bend, a.Y + (b.Y - a.Y) * k + (b.X - a.X) * bend); }
    internal static bool Move(double x, double y)
    {
        again: if (!Free()) return false; var a = new Point(mine.X, mine.Y); var b = new Point(x, y); double far = (b - a).Length; if (far < 2) return true; double ms = Math.Min(650, 180 + far * .45); var w = System.Diagnostics.Stopwatch.StartNew();
        while (true) { double t = Math.Min(1, w.ElapsedMilliseconds / ms); var p = Way(a, b, t); var to = new POINT { X = (int)Math.Round(p.X), Y = (int)Math.Round(p.Y) }; SetCursorPos(to.X, to.Y); GetCursorPos(out mine); if (t >= 1) return true; Thread.Sleep(8); POINT now; GetCursorPos(out now); if (halt) return false; if (Math.Abs(now.X - mine.X) + Math.Abs(now.Y - mine.Y) > 6) goto again; }
    }
    // w: the window it has to be in, or zero
    internal static string Click(double x, double y, IntPtr w, uint button = 2, int times = 1)
    {
        if (!Move(x, y) || !Wait(80)) return Told; if (Walled(GetAncestor(WindowFromPoint(new POINT { X = (int)x, Y = (int)y }), 2))) return Wall; if (w != IntPtr.Zero && GetAncestor(WindowFromPoint(new POINT { X = (int)x, Y = (int)y }), 2) != w) return "something lies over it"; POINT p; GetCursorPos(out p); if (Math.Abs(p.X - x) + Math.Abs(p.Y - y) > 8) return "the mouse was moved";
        for (int i = 0; i < times; i++) { mouse_event(button, 0, 0, 0, IntPtr.Zero); Thread.Sleep(45); mouse_event(button * 2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(60); } return null;
    }
    internal static string Click(UIA.AutomationElement e, IntPtr w, uint button = 2, int times = 1) { var r = e.Current.BoundingRectangle; return r.IsEmpty ? "it is not on the screen" : Click(r.Left + r.Width / 2, r.Top + Math.Min(r.Height / 2, 300), w, button, times); }
    internal static void Wheel(int notches) { if (!Soak.On) mouse_event(0x800, 0, 0, (uint)(notches * 120), IntPtr.Zero); }
    internal static string Keys(params int[] k) { if (!Free()) return Told; if (Walled(Native.GetForegroundWindow())) return Wall; foreach (int x in k) Expander.Press(x, false); Thread.Sleep(30); foreach (int x in k.Reverse()) Expander.Press(x, true); Thread.Sleep(60); return null; }

    // ---- writing ----
    internal const int Long = 300;   // longer ones are pasted
    // Windows' own text fields (Notepad too) get each letter at the cursor: Notepad loses keys that a program presses, however slowly. Everything else gets the real keys of your keyboard; what has no key is pasted
    internal static string Type(string s)
    {
        if (Walled(Native.GetForegroundWindow())) return Wall; s = s.Replace("\r", ""); if (s.Length > Long) return !Free() ? Told : Expander.Exact(s) ? null : "another window came to the front while typing"; IntPtr to = Native.GetForegroundWindow(); uint pid; IntPtr lay = GetKeyboardLayout(Native.GetWindowThreadProcessId(to, out pid));
        IntPtr field = Field();
        for (int i = 0; i < s.Length; i++)
        {
            if (!Free()) return Told; if (Native.GetForegroundWindow() != to) return "another window came to the front while typing"; char c = s[i];
            if (field != IntPtr.Zero) { int n = char.IsHighSurrogate(c) && i + 1 < s.Length ? 2 : 1; IntPtr r; if (SendMessageTimeout(field, 0xC2 /* EM_REPLACESEL, can be undone */, (IntPtr)1, c == '\n' ? "\r\n" : s.Substring(i, n), 2, 1000, out r) == IntPtr.Zero) return "the text field does not answer"; i += n - 1; Thread.Sleep(c == ' ' || c == '\n' ? 30 : 16); continue; }
            int k = c == '\n' ? 0x10D : c == '\t' ? 9 : Key(c, lay);   // a new line with Shift: chats send at Enter alone
            if (k < 0) { int n = 1; while (i + n < s.Length && s[i + n] != '\n' && Key(s[i + n], lay) < 0) n++; if (n == 1) Expander.Exact(s.Substring(i, 1) + ""); else Expander.Exact(s.Substring(i, n)); i += n - 1; Thread.Sleep(120); continue; }
            bool shift = (k & 0x100) != 0, alt = (k & 0x600) == 0x600; if (char.IsLetter(c) && (GetKeyState(0x14) & 1) != 0) shift = !shift; if (alt) { Expander.Press(0x11, false); Expander.Press(0x12, false); } if (shift) Expander.Press(0xA0, false); Expander.Press(k & 0xFF, false); Expander.Press(k & 0xFF, true); if (shift) Expander.Press(0xA0, true); if (alt) { Expander.Press(0x12, true); Expander.Press(0x11, true); }
            Thread.Sleep(c == ' ' || c == '\n' ? 24 : 10);
        }
        return null;
    }
    static IntPtr Field()
    {
        var g = new GUI { Size = Marshal.SizeOf(typeof(GUI)) }; if (!GetGUIThreadInfo(0, ref g) || g.Focus == IntPtr.Zero) return IntPtr.Zero; var c = new System.Text.StringBuilder(100); GetClassName(g.Focus, c, 100); return Regex.IsMatch(c.ToString(), "^(RichEditD2DPT|Edit|RICHEDIT50W|RichEdit20W)$", RegexOptions.IgnoreCase) ? g.Focus : IntPtr.Zero;
    }
    // the key for a letter, +0x100 with Shift, +0x600 with AltGr. -1: none, or one that waits for the next letter
    static int Key(char c, IntPtr lay) { int k = VkKeyScanEx(c, lay); if ((k & 0xFFFF) == 0xFFFF || (k & 0x200) != 0 && (k & 0x400) == 0 || (k & 0x400) != 0 && (k & 0x200) == 0) return -1; return (MapVirtualKeyEx((uint)(k & 0xFF), 2, lay) & 0x80000000) != 0 ? -1 : k & 0x7FF; }

    // ---- changing what is written ----
    static UIA.TextPattern Text(out UIA.AutomationElement f) { f = UIA.AutomationElement.FocusedElement; object p; if (f == null || f.Current.IsPassword || !Pilot.Writes(f)) return null; return f.TryGetCurrentPattern(UIA.TextPattern.Pattern, out p) ? (UIA.TextPattern)p : null; }
    internal static string Clear() { UIA.AutomationElement f; Text(out f); if (f == null || f.Current.IsPassword || !Pilot.Writes(f)) return "The cursor is in no text"; return Keys(0x11, 0x41) ?? Keys(0x2E); }
    // the words are found, marked, and written over
    internal static string Replace(string old, string with) { return Edit(old, r => null, r => with.Length == 0 ? Keys(0x2E) : Type(with)); }
    // what you said has no capitals: "dog" for "Cat" is "Dog"
    internal static string Swap(string old, string with) { return Edit(old, r => null, r => Type(Like(r, with))); }
    internal static string Like(string was, string with) { return was.Length > 0 && with.Length > 0 && char.IsUpper(was[0]) ? char.ToUpper(with[0]) + with.Substring(1) : with; }
    // a word goes with the space before it, or the one after it at the start of a line
    internal static string Drop(string old)
    {
        return Edit(old, r => { var a = r.Clone(); if (a.MoveEndpointByUnit(Start_, UIA.Text.TextUnit.Character, -1) != 0 && a.GetText(1) == " ") return a; a = r.Clone(); return a.MoveEndpointByUnit(End_, UIA.Text.TextUnit.Character, 1) != 0 && a.GetText(-1).EndsWith(" ") ? a : null; }, r => Keys(0x2E));
    }
    // writes something before or after a word
    internal static string Beside(string old, string add, bool before) { return Edit(old, r => null, r => Keys(before ? 0x25 : 0x27) ?? Type(before ? add + " " : " " + add)); }
    const UIA.Text.TextPatternRangeEndpoint Start_ = UIA.Text.TextPatternRangeEndpoint.Start, End_ = UIA.Text.TextPatternRangeEndpoint.End;
    // the last one in the text that is a word of its own ("cat", not "category"); only if there is none, a part of a word
    static UIA.Text.TextPatternRange Seek(UIA.TextPattern p, string old)
    {
        UIA.Text.TextPatternRange part = null; foreach (bool loose in new[] { false, true })
        {
            var left = p.DocumentRange; for (int i = 0; i < 60; i++)
            {
                var r = left.FindText(old, true, loose); if (r == null) break; part = part ?? r; var a = r.Clone(); var b = r.Clone(); bool more = a.MoveEndpointByUnit(Start_, UIA.Text.TextUnit.Character, -1) != 0, after = b.MoveEndpointByUnit(End_, UIA.Text.TextUnit.Character, 1) != 0; string x = a.GetText(-1), y = b.GetText(-1);
                if (Alone(more && x.Length > 0 ? x[0] : ' ', r.GetText(-1), after && y.Length > 0 ? y[y.Length - 1] : ' ')) return r; left.MoveEndpointByRange(End_, r, Start_);
            }
        }
        return part;
    }
    internal static bool Alone(char before, string word, char after) { return word.Length > 0 && !(char.IsLetterOrDigit(before) && char.IsLetterOrDigit(word[0])) && !(char.IsLetterOrDigit(after) && char.IsLetterOrDigit(word[word.Length - 1])); }
    static string Edit(string old, Func<UIA.Text.TextPatternRange, UIA.Text.TextPatternRange> wider, Func<string, string> what)
    {
        UIA.AutomationElement f; var p = Text(out f); if (p == null) return "The text here can't be changed that way"; var r = Seek(p, old); if (r == null) return "\u201C" + (old.Length > 40 ? old.Substring(0, 39) + "\u2026" : old) + "\u201D is not in the text";
        r = wider(r) ?? r; r.Select(); if (!Wait(220)) return Told; var now = p.GetSelection(); if (now.Length != 1 || !string.Equals(now[0].GetText(-1).Trim(), r.GetText(-1).Trim(), StringComparison.Ordinal)) return "It could not be marked"; return what(r.GetText(-1));
    }
    internal static string Last(string what)
    {
        UIA.AutomationElement f; var p = Text(out f); if (f == null || !Pilot.Writes(f)) return "The cursor is in no text"; if (what == "word") return Keys(0x11, 0x23) ?? Keys(0x11, 8); if (p == null) return "The text here can't be read"; string last = Tail(p.DocumentRange.GetText(200000), what); return last.Length == 0 ? "There is no text" : Replace(last, "");
    }
    internal static string Tail(string text, string what)
    {
        string t = text.TrimEnd(); if (what == "line" || what == "paragraph") return t.Substring(t.LastIndexOfAny(new[] { '\r', '\n' }) + 1); var m = Regex.Matches(t, @"[^.!?\r\n]+(?:[.!?]+(?!\s)[^.!?\r\n]*)*[.!?]*"); return m.Count == 0 ? "" : m[m.Count - 1].Value.TrimStart();
    }

    // ---- windows and apps ----
    static UIA.AutomationElement Find(IntPtr w, UIA.ControlType kind, Func<string, Rect, bool> fits)
    {
        try { return UIA.AutomationElement.FromHandle(w).FindAll(UIA.TreeScope.Descendants, new UIA.AndCondition(new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty, kind), new UIA.PropertyCondition(UIA.AutomationElement.IsOffscreenProperty, false))).Cast<UIA.AutomationElement>().FirstOrDefault(e => { var r = e.Current.BoundingRectangle; return !r.IsEmpty && r.Width > 3 && fits(e.Current.Name, r); }); } catch (Exception e) { App.Log("person: " + e.GetType().Name); return null; }
    }
    // the cross in the title bar: the window itself says where it is, in any language. Where it doesn't (Explorer), by its English name
    internal static string Bar(IntPtr w, string name) { Native.RECT at; if (!Native.GetWindowRect(w, out at)) return "it is gone";
        foreach (int y in new[] { 18, 28 }) for (int x = at.Right - 16; x > at.Right - 60 && x > at.Left; x -= 8) { IntPtr hit; if (AskWindow(w, 0x84 /* WM_NCHITTEST */, IntPtr.Zero, (IntPtr)((at.Top + y) << 16 | x & 0xFFFF), 2, 200, out hit) == IntPtr.Zero) break; if ((int)hit == 20 /* HTCLOSE */) return Click(x, at.Top + y, w); }
        string title = UIA.AutomationElement.FromHandle(w).Current.Name;   /* Store apps: "Close Calculator" */ var b = Find(w, UIA.ControlType.Button, (n, r) => (n.Equals(name, StringComparison.OrdinalIgnoreCase) || n.Equals(name + " " + title, StringComparison.OrdinalIgnoreCase)) && r.Top < at.Top + 60 && r.Right > at.Right - 230); return b == null ? "no button" : Click(b, w); }
    internal static string NewTab(IntPtr w) { var b = Find(w, UIA.ControlType.Button, (n, r) => Regex.IsMatch(n, "^(add )?new tab$", RegexOptions.IgnoreCase)); return b == null ? Keys(0x11, 0x54) : Click(b, w); }
    // Start, its name, and Enter on the best match. Windows 11 names its results to nobody, so nothing there can be clicked by name
    internal static string Start(string app)
    {
        IntPtr was = Native.GetForegroundWindow(), tray = Native.FindWindow("Shell_TrayWnd", null); if (!Free()) return Told; UIA.AutomationElement b = null; if (tray != IntPtr.Zero && Native.IsWindowVisible(tray)) b = Find(tray, UIA.ControlType.Button, (n, r) => r.Top < SystemParameters.PrimaryScreenHeight * 4 && (n == "Start" || n == "Start button")); string bad = b == null ? "" : Click(b, tray); if (bad == Told) return bad; if (bad != null) Keys(0x5B);
        IntPtr s = IntPtr.Zero; for (int i = 0; i < 20 && s == IntPtr.Zero; i++) { if (!Wait(100)) return Told; s = Menu(); } if (s == IntPtr.Zero) return "the Start menu did not open"; bad = Type(app); if (bad == Told) { Keys(0x1B); return bad; }
        if (!Wait(1100)) { Keys(0x1B); return Told; } if (Menu() == IntPtr.Zero) return "the Start menu closed"; bad = Keys(0x0D); if (bad != null) return bad; for (int i = 0; i < 40 && (Menu() != IntPtr.Zero || Native.GetForegroundWindow() == IntPtr.Zero); i++) if (!Wait(100)) return Told;
        if (Menu() != IntPtr.Zero) { Keys(0x1B); return "it is not in the Start menu"; } Wait(400); return HeyNotch.Browses(app) ? "a web page opened instead" : null;
    }
    static IntPtr Menu() { var w = Native.GetForegroundWindow(); uint id; Native.GetWindowThreadProcessId(w, out id); try { using (var p = System.Diagnostics.Process.GetProcessById((int)id)) return Regex.IsMatch(p.ProcessName, "^(SearchHost|SearchApp|StartMenuExperienceHost|SearchUI)$", RegexOptions.IgnoreCase) ? w : IntPtr.Zero; } catch (ArgumentException) { return IntPtr.Zero; } }
    // a tab with nothing in it yet is used, as anybody would
    internal static bool Empty(string title) { return Regex.IsMatch(title, "^(new tab|new private tab|speed dial|start page)\\b", RegexOptions.IgnoreCase); }
    // in a new tab of the browser in front: the address, letter by letter
    internal static string Web(IntPtr w, string what)
    {
        string bad = Empty(Pilot.TitleOf(w)) ? null : NewTab(w); if (bad != null) return bad; if (!Wait(350)) return Told; bad = Keys(0x11, 0x4C) ?? Type(what); if (bad != null) return bad; return Keys(0x2E) ?? Keys(0x0D);   // Delete: without what the browser adds by itself
    }

    [StructLayout(LayoutKind.Sequential)] struct GUI { public int Size, Flags; public IntPtr Active, Focus, Capture, Menu, Move, Caret; public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUI g);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr w, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr w, uint m, IntPtr a, string l, uint how, uint ms, out IntPtr r);
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr AskWindow(IntPtr w, uint m, IntPtr a, IntPtr l, uint how, uint ms, out IntPtr r);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, IntPtr extra);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w, uint how);
    [DllImport("user32.dll")] static extern short GetKeyState(int k);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern short VkKeyScanEx(char c, IntPtr layout);
    [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint k, uint how, IntPtr layout);

    internal static void Test(Action<string, bool> check)
    {
        Point a = new Point(0, 0), b = new Point(400, 0); check("person: the cursor leaves softly and arrives exactly", Way(a, b, 0) == a && (Way(a, b, 1) - b).Length < .01 && Way(a, b, .1).X < 20 && Math.Abs(Way(a, b, .5).X - 200) < 1);
        check("person: the last sentence and the last line", Tail("One. Two is 3.5 long. Three here.\r\n", "sentence") == "Three here." && Tail("One. Two is 3.5 long.", "sentence") == "Two is 3.5 long." && Tail("a\r\nb c\r\n", "line") == "b c" && Tail("", "sentence") == "");
        check("person: a word of its own, and the capital of the one it replaces", Alone(' ', "cat", '.') && !Alone(' ', "cat", 'e') && !Alone('s', "cat", ' ') && Alone('a', ", b", ' ') && Like("Cat", "dog") == "Dog" && Like("cat", "dog") == "dog");
        check("person: an empty tab is used, one with a page is not", Empty("New tab and 1 more page - Personal - Microsoft Edge") && Empty("New Tab - Google Chrome") && !Empty("How to open a new tab - Google Chrome"));
        IntPtr us = GetKeyboardLayout(0); check("person: letters have keys, other scripts none", Key('a', us) > 0 && Key('\u0D05', us) == -1);
    }
}
