using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// Germu's own live wallpaper player: shows lively\index.html behind the desktop icons with the web engine that is part
// of Windows (WebView2). It replaced Lively Wallpaper, which needed three more programs of its own for the same page.
// It has its own thread: a window inside Explorer's desktop shares its input queue with Explorer, and the notch must not.
static class Desk
{
    [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out Native.RECT r, int size);

    class Surface : Form
    {
        public Surface() { DoubleBuffered = true; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(5, 7, 10); }
        // light mode: the one picture instead of the page, with the time on it
        internal Bitmap Still; internal string Time = "";
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Still == null) { base.OnPaint(e); return; } var g = e.Graphics; g.DrawImage(Still, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel); if (Time.Length == 0 || !Settings.Bool("clock.on", true)) return;
            float s = (float)Settings.Num("clock.s", 1, .2, 4), big = Width * .05f * s, x = Width * (float)Settings.Num("clock.x", .5, 0, 1), y = Height * (float)Settings.Num("clock.y", .205, 0, 1); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            string own = Scene.One("clock.font", Scene.ClockFonts), name = Scene.ClockFaces[Array.IndexOf(Scene.ClockFonts, own)]; double thick = Scene.ClockThick; int lit = (int)(255 * Math.Min(1, Scene.ClockLight)); if (own == "") name = thick < .75 ? "Segoe UI Light" : thick > 1.2 ? "Segoe UI Black" : name;
            var bold = FontStyle.Regular; if (own != "" && thick > .75) try { using (var fam = new FontFamily(name)) if (fam.IsStyleAvailable(FontStyle.Bold)) bold = FontStyle.Bold; } catch (ArgumentException) { }   // not on this PC: Windows takes another one
            using (var f = new Font(name, big, bold, GraphicsUnit.Pixel)) using (var d = new Font(name, big * .3f, bold, GraphicsUnit.Pixel)) using (var white = new SolidBrush(Color.FromArgb(lit, 255, 255, 255))) using (var mid = new StringFormat { Alignment = StringAlignment.Center }) using (var dark = new SolidBrush(Color.FromArgb(110 * lit / 255, 0, 0, 0)))
            { string day = DateTime.Now.ToString("dddd, d MMMM"); foreach (var b in new[] { dark, white }) { float o = b == white ? 0 : Math.Max(1, big * .03f); g.DrawString(Time, f, b, x, y + o, mid); g.DrawString(day, d, b, x, y + o + big * 1.25f, mid); } }
        }
        protected override void Dispose(bool all) { if (all && Still != null) { Still.Dispose(); Still = null; } base.Dispose(all); }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x80000; return p; } }   // no activation, no Alt+Tab, layered (Windows 11's desktop needs it)
    }

    // Measured against --in-process-gpu and --disable-gpu: those save about 60 MB but draw everything on the processor (a whole core).
    internal static string Flags = "--autoplay-policy=no-user-gesture-required --disable-features=HardwareMediaKeyHandling,msSmartScreenProtection,Translate,OptimizationHints,MediaRouter,WebRtcHideLocalIpsWithMdns" + Lean;
    // the web engine keeps at most 30 MB of pages, and fetches none of a browser's extras (lists against advertising and the like)
    internal const string Lean = " --disk-cache-size=30000000 --disable-component-update";
    // what it leaves behind and nobody reads: those extras, old crash reports, measurements. Before it starts, so nothing of it is in use
    internal static System.Threading.Tasks.Task Sweep(string folder) { return System.Threading.Tasks.Task.Run(() => { string at = Path.Combine(Settings.DataDir, folder, "EBWebView"); foreach (var d in new[] { "Subresource Filter", "component_crx_cache", "BrowserMetrics", @"Crashpad\reports" }) try { if (Directory.Exists(Path.Combine(at, d))) foreach (var f in new DirectoryInfo(Path.Combine(at, d)).GetFiles("*", SearchOption.AllDirectories)) if (!d.StartsWith("Crash") || f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-3)) try { f.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { } } catch (Exception e) { App.Log("sweep: " + e.Message); } }); }
    const int NapAfter = 60, NapFull = 3;   // seconds covered before the web engine is closed; behind a full-screen video or game you won't want it back soon
    static IntPtr hwnd;
    static DateTime restAt;
    static Surface form;
    static CoreWebView2Controller view;
    static CoreWebView2Environment env;
    static DateTime smallAt = DateTime.UtcNow;
    static bool building, paused;   // building: opening or closing the page, Look waits
    static volatile bool photo, noEngine; static bool told;   // photo: there is one to show; until then the page would only hide your own wallpaper. noEngine: Windows has no WebView2
    static int failures, retry;
    static System.Windows.Forms.Timer look;
    static Control post;

    public static void Start()
    {
        photo = Wallpaper.On && Wallpaper.Current() != null; Settings.Changed += () => noEngine = false;
        var t = new Thread(() =>
        {
            post = new Control(); post.CreateControl(); var h = post.Handle;
            look = new System.Windows.Forms.Timer { Interval = 250 };
            look.Tick += (s, e) => { try { Pace(view != null && Untouched.Now()); Look(); if ((DateTime.UtcNow - smallAt).TotalSeconds >= 10) { smallAt = DateTime.UtcNow; KeepSmall(); } } catch (Exception x) { App.Log("desk: " + x.Message); } };
            look.Start(); Untouched.Woke += () => post.BeginInvoke(new Action(() => Pace(false)));
            Build();
            Application.Run();
        }) { IsBackground = true, Name = "desk" };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }

    public static bool Awake { get { return view != null && !paused && !building; } }   // the page is open and you can see it

    // Something changed: the page looks right away instead of at its next look.
    static volatile bool stale = true; static DateTime shownAt; static int part;   // stale: the picture on show is of something else
    internal static void Stale() { stale = true; }
    public static void PhotoChanged() { photo = stale = true; Page("checkWallpaper()"); }
    public static void Page(string js) { if (post != null) post.BeginInvoke(new Action(async () => { try { if (view == null) return; string said = await view.CoreWebView2.ExecuteScriptAsync(js); if (App.Tracing && said != "null") App.Log("page: " + said); } catch (Exception e) { App.Log("desk: " + e.Message); } })); }

    // For things that change many times a second (a drag, a colour under the cursor): only the newest of each kind is sent,
    // and never while the page is still busy with the one before, so the desktop can't fall behind.
    static readonly Dictionary<string, string> newest = new Dictionary<string, string>();
    static bool sending;
    public static void Latest(string kind, string js)
    {
        lock (newest) { newest[kind] = js; if (sending || post == null) return; sending = true; }
        post.BeginInvoke(new Action(Send));
    }
    static async void Send()
    {
        for (;;)
        {
            string js;
            lock (newest) { if (newest.Count == 0) { sending = false; return; } js = string.Join(";", newest.Values); newest.Clear(); }
            try { if (view != null) await view.CoreWebView2.ExecuteScriptAsync(js); } catch (Exception e) { App.Log("desk: " + e.Message); }
        }
    }

    static async void Build()
    {
        if (building || !photo || noEngine) return;
        building = true;
        try
        {
            var root = Native.FindWindow("Progman", null);
            if (root == IntPtr.Zero) return;                       // Explorer is restarting: Look tries again
            if (form == null)
            {
                Layer(root);
                form = new Surface(); form.Bounds = Scr.Px;
                hwnd = form.Handle; SetLayeredWindowAttributes(hwnd, 0, 0, 2);   // unseen until the page is drawn: no dark flash over the photo
                Attach(hwnd); form.Show(); Attach(hwnd);
            }
            await Sweep("webview"); env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.DataDir, "webview"), new CoreWebView2EnvironmentOptions(Flags));
            var v = await env.CreateCoreWebView2ControllerAsync(hwnd);
            v.DefaultBackgroundColor = Color.FromArgb(5, 7, 10);
            v.Bounds = new Rectangle(Point.Empty, form.Size);
            var c = v.CoreWebView2;
            c.Settings.AreDevToolsEnabled = c.Settings.AreDefaultContextMenusEnabled = c.Settings.IsStatusBarEnabled = c.Settings.AreHostObjectsAllowed = false;
            // the page is ours and only ever shows files beside it: nothing may take it anywhere else
            string page = new Uri(Path.Combine(Wallpaper.Live, "index.html")).AbsoluteUri;
            c.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith(page, StringComparison.OrdinalIgnoreCase)) e.Cancel = true; };
            c.NewWindowRequested += (s, e) => e.Handled = true;
            c.WebMessageReceived += (s, e) => { try { string m = e.TryGetWebMessageAsString(); if (!Scene.Heard(m)) Stage.FromPage(m); } catch (Exception x) { App.Log("desk: " + x.Message); } };
            c.ProcessFailed += (s, e) => { App.Log("desk: web engine stopped (" + e.ProcessFailedKind + "), starting it again"); post.BeginInvoke(new Action(Drop)); };
            var loaded = new System.Threading.Tasks.TaskCompletionSource<bool>();
            c.NavigationCompleted += (s, e) => loaded.TrySetResult(e.IsSuccess);
            c.SetVirtualHostNameToFolderMapping("desk.g-notch", Wallpaper.Live, CoreWebView2HostResourceAccessKind.Allow);   // only inside this engine: so the page can read the colours of the video it draws in letters
            c.Navigate(page); if (form.Still != null) v.IsVisible = false;   // the last picture stays until the new one can be taken
            view = v;
            await System.Threading.Tasks.Task.WhenAny(loaded.Task, System.Threading.Tasks.Task.Delay(10000));
            await System.Threading.Tasks.Task.Delay(300);            // the song, its cover and the clock arrive just after the page
            if (view != v) return;                                   // stopped meanwhile
            v.IsVisible = true; if (form.Still == null) for (int a = 25; a <= 255 && view == v; a += 23) { SetLayeredWindowAttributes(hwnd, 0, (byte)a, 2); await System.Threading.Tasks.Task.Delay(25); }   // fades in
            paused = false; failures = 0; shownAt = DateTime.UtcNow;
        }
        catch (WebView2RuntimeNotFoundException e)   // trying again is no use until something changes
        {
            noEngine = true; Drop(); if (told) return; told = true; App.Log("desk: " + e.Message);
            App.UI.BeginInvoke(new Action(() => Notify.Own("germu.desk", "The live desktop can't show", "Windows is missing Microsoft Edge WebView2. Install it, then start G-Notch again.", Tuple.Create<string, Action>("Get it", () => System.Diagnostics.Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/")))));
        }
        catch (Exception e) { failures++; App.Log("desk: " + e.Message); Drop(); }
        finally { building = false; }
    }
    // Every 10 s: Germu and its web engine together stay under 200 MB. From 170 MB on, memory that is not in use is handed
    // back; if that isn't enough for half a minute, the web engine starts afresh (the photo shows for about a second).
    // Counted like Task Manager's Memory column: what only these programs hold.
    static int high; static DateTime freshAt;
    // only when the web engine is what is heavy: with the notch itself at 140 MB (films in the settings) a fresh desktop would flicker and win nothing
    internal static bool Afresh(double all, double web) { return all > 190 && web > all / 2; }
    static void KeepSmall()
    {
        if (DeskLayout.Moving || Theme.Trying || Stage.Streaming) return;   // handing memory back makes everything stutter for a moment: not in the middle of a drag
        var ids = new List<int> { System.Diagnostics.Process.GetCurrentProcess().Id };
        if (view != null) try { foreach (var p in env.GetProcessInfos()) ids.Add(p.ProcessId); } catch (Exception) { }
        double own = Ram.Private(ids[0]), mb = own + ids.Skip(1).Sum(id => Ram.Private(id));
        OwnCost.Heard(ids, mb); if (mb < 170) { high = 0; return; }
        GC.Collect();
        foreach (int id in ids) Ram.HandBack(id);
        high = Afresh(mb, mb - own) ? high + 1 : 0;
        if (high < 3 || view == null || building || DateTime.Now - freshAt < TimeSpan.FromMinutes(5)) return;
        high = 0; freshAt = DateTime.Now; App.Log("desk: " + mb.ToString("0") + " MB, " + (mb - own).ToString("0") + " of it the web engine, starting that afresh"); Nap();
    }
    // Light mode: the page opens for some seconds, one picture of it is kept, and the web engine closes with all its memory. True: there is nothing more to do
    static bool Still(bool rest)
    {
        if (!LightMode.Still || Stage.Streaming || DeskLayout.Moving) { if (form.Still != null) { var had = form.Still; form.Still = null; had.Dispose(); stale = true; if (view == null) SetLayeredWindowAttributes(hwnd, 0, 0, 2); form.Invalidate(); } return false; }
        int now = DateTime.Now.DayOfYear * 8 + DateTime.Now.Hour / 3; if (now != part) { part = now; stale = true; }   // a living wallpaper has its own light in the morning and at night
        if (form.Still != null) { string t = DateTime.Now.ToString("t"); if (t != form.Time) { form.Time = t; form.Invalidate(); } }
        if (form.Still != null && form.Still.Size != form.Size) stale = true;   // another resolution
        if (view == null) return form.Still != null && !stale;
        if (rest) { CloseView(); if (form.Still == null) SetLayeredWindowAttributes(hwnd, 0, 0, 2); return true; }
        if (DateTime.UtcNow - shownAt > TimeSpan.FromSeconds(4)) TakeStill(); return true;
    }
    static async void TakeStill()
    {
        building = true; stale = false;
        try
        {
            var v = view.CoreWebView2; await v.ExecuteScriptAsync("document.body.classList.add('still')"); await System.Threading.Tasks.Task.Delay(300);
            using (var m = new MemoryStream()) { await v.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, m); m.Position = 0; using (var p = new Bitmap(m)) { var b = new Bitmap(form.Width, form.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b)) g.DrawImage(p, 0, 0, b.Width, b.Height); var had = form.Still; form.Still = b; if (had != null) had.Dispose(); } }
            form.Time = DateTime.Now.ToString("t"); CloseView(); form.Invalidate(); if (App.Tracing) using (var see = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(see, new Rectangle(0, 0, see.Width, see.Height)); see.Save(Path.Combine(Path.GetTempPath(), "germu-still.jpg"), System.Drawing.Imaging.ImageFormat.Jpeg); } App.Log("desk: a still picture, the web engine is closed");
        }
        catch (Exception e) { App.Log("desk: still picture: " + e.Message); CloseView(); if (form != null && form.Still == null) SetLayeredWindowAttributes(hwnd, 0, 0, 2); }   // Windows' own wallpaper shows instead
        finally { building = false; }
    }
    static void Drop()
    {
        CloseView();
        var f = form; form = null; hwnd = IntPtr.Zero;
        if (f != null) try { f.Dispose(); } catch (Exception) { }
    }
    static void CloseView()
    {
        var v = view; view = null; paused = false;
        if (v != null) try { v.Close(); } catch (Exception) { }
    }

    // Covered for a while: the web engine closes and gives all its memory back. Until the page is back (about a second
    // after you see the desktop again) the Windows wallpaper shows, which is the same photo.
    static void Nap() { SetLayeredWindowAttributes(hwnd, 0, 0, 2); CloseView(); }
    // Asks Explorer to give the Windows photo a layer of its own; without it Explorer paints the photo over the page.
    static void Layer(IntPtr root) { IntPtr r; SendMessageTimeout(root, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out r); }
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr r);

    // Inside Explorer's desktop window, directly under the icons. Before Windows 11 24H2 the layer is a WorkerW of its own.
    static Rectangle at;
    static void Attach(IntPtr h)
    {
        var root = Native.FindWindow("Progman", null);
        var icons = FindWindowEx(root, IntPtr.Zero, "SHELLDLL_DefView", null);
        var b = Scr.Px; var host = root;
        if (icons == IntPtr.Zero)
        {
            IntPtr layer = IntPtr.Zero;
            Native.EnumWindows((w, l) => { if (FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) layer = FindWindowEx(IntPtr.Zero, w, "WorkerW", null); return true; }, IntPtr.Zero);
            if (layer != IntPtr.Zero) host = layer;
        }
        var v = SystemInformation.VirtualScreen;
        if (GetParent(h) != host) { Native.SetWindowLong(h, -16, (Native.GetWindowLong(h, -16) & 0x7FFFFFFF) | 0x40000000); SetParent(h, host); }   // pop-up window -> child window
        at = b; SetWindowPos(h, icons, b.X - v.X, b.Y - v.Y, b.Width, b.Height, 0x0010);
    }

    static DateTime? hidden;
    // the switch in the settings: seen right away, not at the next look
    public static void Turn(bool on) { if (post != null) post.BeginInvoke(new Action(() => { try { if (on) { photo = true; retry = failures = 0; } Pace(false); Look(); } catch (Exception e) { App.Log("desk: " + e.Message); } })); }
    static void Pace(bool slow) { int ms = slow ? 1000 : 250; if (look.Interval != ms) look.Interval = ms; }
    // Four times a second, once a second while nobody touches the PC: still attached? still the screen's size? can anyone see it?
    static void Look()
    {
        if (building) return;
        if (!Wallpaper.On) { photo = false; if (form == null) return; if (hidden == null) { hidden = DateTime.UtcNow; SetLayeredWindowAttributes(hwnd, 0, 0, 2); if (App.Tracing) App.Log("switch: page hidden " + Environment.TickCount); } else if ((DateTime.UtcNow - hidden.Value).TotalSeconds > 20) { hidden = null; Drop(); } return; }   // your own wallpaper is in sight at once; the page waits a little in case you change your mind
        if (hidden != null) { hidden = null; if (form != null && (view != null || form.Still != null)) { SetLayeredWindowAttributes(hwnd, 0, 255, 2); if (App.Tracing) App.Log("switch: page back " + Environment.TickCount); } }
        if (form != null && !IsWindow(hwnd)) Drop();                 // Explorer restarted and took the window with it
        if (form == null) { if (retry++ % (2 << Math.Min(failures, 5)) == 0) Build(); return; }
        var root = Native.FindWindow("Progman", null);
        var icons = root == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(root, IntPtr.Zero, "SHELLDLL_DefView", null);
        var size = Scr.Px.Size;   // of the screen G-Notch is on
        if (icons != IntPtr.Zero && FindWindowEx(root, IntPtr.Zero, "WorkerW", null) == IntPtr.Zero) { Layer(root); Attach(hwnd); }   // a new Windows wallpaper rebuilds the layers
        if (form.Size != size || at != Scr.Px || (icons != IntPtr.Zero && Native.GetWindow(icons, 2) != hwnd)) { Attach(hwnd); if (view != null) view.Bounds = new Rectangle(Point.Empty, size); }   // 2 = the window right below
        bool full = Full(), rest = full || Covered() || OnBatteryRest() && !Trying;
        if (Still(rest)) return;
        if (view == null) { if (!rest) Build(); return; }            // napping
        if (rest != paused) Rest(rest);
        else if (rest && DateTime.Now - restAt > TimeSpan.FromSeconds(full ? NapFull : NapAfter)) { Nap(); if (full) App.Log("desk: closed behind a full-screen window"); }
    }
    // The page keeps its last picture on screen but stops all work, and the engine gives back what memory it can.
    static async void Rest(bool rest)
    {
        paused = rest; restAt = DateTime.Now;
        try
        {
            view.CoreWebView2.MemoryUsageTargetLevel = rest ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal;
            await view.CoreWebView2.ExecuteScriptAsync("window.germuRest && germuRest(" + (rest ? "true" : "false") + ")");
        }
        catch (Exception e) { App.Log("desk: " + e.Message); }
    }
    internal static volatile bool Trying;   // you look at another wallpaper: also on battery
    static bool OnBatteryRest()
    {
        if (Settings.Bool("desk.keep", true)) return false;
        return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline || Osd.Saver;
    }

    internal static void Bench(Action<string, int, Action> time) { time("desktop covered", 500, () => Covered()); }
    // True when windows hide the whole desktop: one maximized window, or several side by side.
    // a browser's video, a player or a game over the whole of our screen, whatever kind of window it uses: some would look see-through to Covered
    static bool Full()
    {
        IntPtr h = Native.GetForegroundWindow(); if (h == IntPtr.Zero) return false; uint pid; Native.GetWindowThreadProcessId(h, out pid); if (pid == Me) return false;
        var cls = new StringBuilder(64); Native.GetClassName(h, cls, 64); Native.RECT r; return Native.GetWindowRect(h, out r) && Over(cls.ToString(), Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), Scr.Px) && !Films(pid);
    }
    // Tools that record or snip the screen lay a see-through window over all of it: the desktop is still seen, and it is what is being filmed
    static uint filmPid; static bool filmIs;
    static bool Films(uint pid) { if (pid != filmPid) { filmPid = pid; try { using (var p = System.Diagnostics.Process.GetProcessById((int)pid)) filmIs = Filming(p.ProcessName); } catch (Exception) { filmIs = false; } } return filmIs; }
    internal static bool Filming(string app) { return Array.IndexOf(new[] { "snippingtool", "screenclippinghost", "screensketch", "gamebar", "gamebarftserver", "nvidia overlay", "nvidia share", "sharex", "lightshot", "greenshot", "bdcam", "screenrec", "powertoys.measuretoolui", "powertoys.powerocr", "zoomit", "zoomit64" }, (app ?? "").ToLowerInvariant()) >= 0; }
    static readonly uint Me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
    internal static bool Over(string kind, Rectangle window, Rectangle screen) { return kind != "Progman" && kind != "WorkerW" && kind != "Shell_TrayWnd" && kind != "XamlExplorerHostIslandWindow" && kind != "ForegroundStaging" && window.Contains(screen); }
    static bool Covered()
    {
        var rects = new List<Rectangle>(); var cls = new StringBuilder(64);
        Native.EnumWindows((h, l) =>
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return true;
            int cloaked; if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;   // another virtual desktop, a sleeping store app
            int ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
            if ((ex & 0x20) != 0 || ((ex & 0x80000) != 0 && !Native.IsZoomed(h))) return true;   // see-through overlays (the notch, dock, game overlays)
            cls.Clear(); Native.GetClassName(h, cls, 64); string n = cls.ToString();
            if (n == "Progman" || n == "WorkerW") return true;
            Native.RECT r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) return true;   // the frame without its shadow
            r = Scr.Ours(r); uint pid; if (Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom).Contains(Scr.Area)) { Native.GetWindowThreadProcessId(h, out pid); if (Films(pid)) return true; } rects.Add(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
            return true;
        }, IntPtr.Zero);
        return Hides(Scr.Area, rects);
    }
    internal static bool Hides(Rectangle area, List<Rectangle> rects)
    {
        var left = new List<Rectangle> { area };
        foreach (var r in rects)
        {
            var next = new List<Rectangle>();
            foreach (var a in left)
            {
                var x = Rectangle.Intersect(a, r);
                if (x.Width <= 0 || x.Height <= 0) { next.Add(a); continue; }
                next.Add(Rectangle.FromLTRB(a.Left, a.Top, a.Right, x.Top)); next.Add(Rectangle.FromLTRB(a.Left, x.Bottom, a.Right, a.Bottom));
                next.Add(Rectangle.FromLTRB(a.Left, x.Top, x.Left, x.Bottom)); next.Add(Rectangle.FromLTRB(x.Right, x.Top, a.Right, x.Bottom));
            }
            next.RemoveAll(a => a.Width <= 0 || a.Height <= 0); left = next;
        }
        double open = 0; foreach (var a in left) open += (double)a.Width * a.Height;
        return open < area.Width * (double)area.Height * 0.02;   // slivers between windows don't count
    }
}

static class Ram
{
    [StructLayout(LayoutKind.Sequential)]
    struct Counters { public uint cb, Faults; public UIntPtr PeakWs, Ws, PeakPaged, Paged, PeakNonPaged, NonPaged, Pagefile, PeakPagefile, PrivateUsage, PrivateWs; public ulong SharedCommit; }
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")] static extern bool GetProcessMemoryInfo(IntPtr h, ref Counters c, uint size);
    [DllImport("kernel32.dll", EntryPoint = "K32EmptyWorkingSet")] static extern bool EmptyWorkingSet(IntPtr h);

    // MB in Task Manager's Memory column
    public static double Private(int id)
    {
        IntPtr h = OpenProcess(0x1000, false, id); if (h == IntPtr.Zero) return 0;
        try { var c = new Counters(); c.cb = (uint)Marshal.SizeOf(typeof(Counters)); return GetProcessMemoryInfo(h, ref c, c.cb) ? c.PrivateWs.ToUInt64() / 1048576.0 : 0; }
        finally { CloseHandle(h); }
    }
    public static void HandBack(int id)
    {
        IntPtr h = OpenProcess(0x1100, false, id); if (h == IntPtr.Zero) return;
        try { EmptyWorkingSet(h); } finally { CloseHandle(h); }
    }
}
