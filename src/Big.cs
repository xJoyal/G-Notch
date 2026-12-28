using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

// G-Notch draws with the processor: the notch is small, and the graphics card would cost memory all day. A large window is too much for that (12 frames a second in full screen), so the card is on while one is open.
static class Card
{
    static readonly System.Collections.Generic.HashSet<Window> open = new System.Collections.Generic.HashSet<Window>(); internal static bool Soft;   // Soft: this start draws with the processor
    public static void For(Window w, bool rests = false) { if (rests) Rests(w); w.SourceInitialized += (s, e) => { open.Add(w); Look(); }; w.Closed += (s, e) => { open.Remove(w); Look(); }; object aside = null; w.StateChanged += (s, e) => { if (Soft && w.WindowState == WindowState.Minimized) { if (w.Content != null) { aside = w.Content; w.Content = null; } } else if (aside != null) { w.Content = aside; aside = null; } Look(); }; }   // a minimized window is not drawn again and would hold on to what the card keeps for it, over 100 MB: its content waits beside it
    // left open but not used for a minute: it stands there as before, drawn by the processor, and the card's memory is free until you click it
    static readonly System.Collections.Generic.HashSet<Window> resting = new System.Collections.Generic.HashSet<Window>();
    static void Rests(Window w)
    {
        var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) }; wait.Tick += (s, e) => { wait.Stop(); resting.Add(w); Look(); };
        w.Deactivated += (s, e) => wait.Start(); w.Activated += (s, e) => { wait.Stop(); if (resting.Remove(w)) Look(); }; w.Closed += (s, e) => { wait.Stop(); resting.Remove(w); };
    }
    static void Look() { if (!Soft) return; bool seen = false; foreach (var w in open) seen |= w.WindowState != WindowState.Minimized && !resting.Contains(w);   // a minimized one kept the card on, with 200 MB, until it was closed
        var m = seen ? RenderMode.Default : RenderMode.SoftwareOnly; if (RenderOptions.ProcessRenderMode != m) RenderOptions.ProcessRenderMode = m; }
}

// A window over the whole screen that fades in and out. It is opaque inside, so the graphics card draws it all and large movements stay smooth.
class Big : Window
{
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr Long(IntPtr h, int i); [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr Long(IntPtr h, int i, IntPtr v);
    protected readonly Grid Room = new Grid(); protected bool Going, Held; double seen; IntPtr me; readonly SpringRun fade;
    protected Big(string title)
    {
        Card.For(this); Title = title; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Background = Brushes.Black; WindowStartupLocation = WindowStartupLocation.Manual; Left = Scr.L; Top = Scr.T; Width = Scr.W; Height = Scr.H; Content = Room; FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); UseLayoutRounding = true; FocusVisualStyle = null;
        fade = new SpringRun(dt => { double to = Going ? 0 : 1; seen = to > seen ? Math.Min(1, seen + dt / .28) : Math.Max(0, seen - dt / .22); See(); if (Going && seen <= 0) { Dispatcher.BeginInvoke(new Action(Close)); return false; } return Math.Abs(seen - to) > 0; });
        SourceInitialized += (s, e) => { me = new WindowInteropHelper(this).Handle; Long(me, -20, new IntPtr(Long(me, -20).ToInt64() | 0x80000 | 0x80)); See(); }; Loaded += (s, e) => { Activate(); Focus(); fade.Go(); };
        Deactivated += (s, e) => { if (!Held) Leave(); }; MouseRightButtonUp += (s, e) => { e.Handled = true; Leave(); }; KeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Leave(); } };
    }
    void See() { if (me != IntPtr.Zero) SetLayeredWindowAttributes(me, 0, (byte)Math.Round(255 * seen), 2); }
    public void Leave() { if (Going) return; Going = true; Leaving(); fade.Go(); }
    protected virtual void Leaving() { }
}
