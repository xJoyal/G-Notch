using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Windows.Threading;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

// Windows notifications (energy saver, Windows Security, Discord, Telegram...) shown in the notch.
// Germu reads them from Windows' notification centre, so they still stay there (Win+N).
// Windows' own banner can't be switched off from an app on this build: turn on Do not disturb so only the notch shows them.
// A long notification, shown in full at the bottom right like Windows' own banner. Click opens the app, × closes it;
// it stays 5 s plus a second per 60 characters (at most 15 s), and doesn't go while the cursor is on it. New ones stack above.
class NoteCard : System.Windows.Window
{
    static readonly List<NoteCard> open = new List<NoteCard>();
    const double W = 364, Gap = 10, Margin = 16;
    readonly System.Windows.Controls.Border card; readonly System.Windows.Controls.WrapPanel acts;

    public static void Show(Notify.Item it, System.Windows.Media.ImageSource icon) { new NoteCard(it, icon).Place(); }

    // the card in neon at one moment, for the pictures --render makes
    internal static NoteCard Posed(int kind) { var c = new NoteCard(new Notify.Item { App = "Messages", AppId = "", Title = "Aurora", Body = "The train leaves at nine from platform four. Bring the tickets, the blue bag and something to read, and call me when you are in." }, null); c.neon.Pose(kind, kind, .6, true, LoopMark.Ink != UI.White); return c; }
    NeonNote neon;
    NoteCard(Notify.Item it, System.Windows.Media.ImageSource icon)
    {
        UI.Overlay(this, true);
        Width = W; SizeToContent = System.Windows.SizeToContent.Height;
        var head = new System.Windows.Controls.DockPanel { Margin = new System.Windows.Thickness(0, 0, 0, 8) };
        System.Windows.UIElement ic = icon != null ? (System.Windows.UIElement)new System.Windows.Controls.Image { Source = icon, Width = 16, Height = 16 } : UI.Glyph("\uEA8F", 14, UI.White);
        System.Windows.Controls.DockPanel.SetDock(ic, System.Windows.Controls.Dock.Left); head.Children.Add(ic);
        var x = UI.IconButton("\uE711", 10, () => Close(), "Dismiss");
        System.Windows.Controls.DockPanel.SetDock(x, System.Windows.Controls.Dock.Right); head.Children.Add(x);
        var keep = UI.IconButton("\uE840", 10, () => { Close(); Bubble.Keep(it, icon, "\uEA8F", 1); }, "Keep it beside the notch"); System.Windows.Controls.DockPanel.SetDock(keep, System.Windows.Controls.Dock.Right); head.Children.Add(keep);
        var app = UI.Text(string.IsNullOrEmpty(it.App) ? "Notification" : it.App, 12, UI.Grey, System.Windows.FontWeights.Normal);
        app.Margin = new System.Windows.Thickness(8, 0, 0, 0); app.VerticalAlignment = System.Windows.VerticalAlignment.Center; head.Children.Add(app);
        var body = new System.Windows.Controls.StackPanel();
        body.Children.Add(head);
        var title = UI.Text(it.Title, 14, UI.White, System.Windows.FontWeights.SemiBold); title.TextWrapping = System.Windows.TextWrapping.Wrap; body.Children.Add(title);
        if (it.Body.Length > 0) { var b = UI.Text(it.Body, 13, UI.Grey, System.Windows.FontWeights.Normal); b.TextWrapping = System.Windows.TextWrapping.Wrap; b.Margin = new System.Windows.Thickness(0, 3, 0, 0); body.Children.Add(b); }
        if (it.Acts.Length > 0) { var row = new System.Windows.Controls.WrapPanel { Margin = new System.Windows.Thickness(0, 10, 0, -6) }; foreach (var a in it.Acts) { var act = a.Item2; row.Children.Add(Kit.Pill(a.Item1, () => { Close(); act(); })); } body.Children.Add(row); acts = row; }
        card = new System.Windows.Controls.Border { Background = UI.Black, CornerRadius = new System.Windows.CornerRadius(12), Padding = new System.Windows.Thickness(16, 12, 10, 16), Child = body, Cursor = System.Windows.Input.Cursors.Hand };
        card.MouseLeftButtonUp += (s, e) => { if (e.OriginalSource is System.Windows.DependencyObject && (IsInside(x, (System.Windows.DependencyObject)e.OriginalSource) || IsInside(keep, (System.Windows.DependencyObject)e.OriginalSource) || acts != null && IsInside(acts, (System.Windows.DependencyObject)e.OriginalSource))) return; Close(); Notify.Open(it); };
        if (it.Art != null) { var art = it.Art(); art.Margin = new System.Windows.Thickness(0, 0, 14, 0); art.VerticalAlignment = System.Windows.VerticalAlignment.Top; System.Windows.Controls.DockPanel.SetDock(art, System.Windows.Controls.Dock.Left); card.Child = null; card.ClipToBounds = true; card.Child = new System.Windows.Controls.DockPanel { Children = { art, body } }; }
        neon = new NeonNote(card, title, (System.Windows.FrameworkElement)ic); Content = NeonNote.On ? (object)new System.Windows.Controls.Grid { Children = { card, neon } } : card; if (NeonNote.On) { neon.Opacity = 1; Loaded += (s, e) => neon.Play(true, LoopMark.Ink != UI.White); }
        var until = DateTime.Now.AddSeconds(Math.Min(15, 5 + (it.Title.Length + it.Body.Length) / 60));
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        t.Tick += (s, e) => { if (IsMouseOver) until = DateTime.Now.AddSeconds(2); else if (DateTime.Now >= until) { t.Stop(); Close(); } };
        t.Start();
        Closed += (s, e) => { t.Stop(); open.Remove(this); Restack(); };
    }

    static bool IsInside(System.Windows.DependencyObject parent, System.Windows.DependencyObject d)
    {
        for (; d != null; d = System.Windows.Media.VisualTreeHelper.GetParent(d)) if (d == parent) return true;
        return false;
    }

    void Place()
    {
        open.Add(this);
        Opacity = 0; Show(); Restack();
        BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
    }

    // newest at the bottom, older ones pushed up; above Germu's dock when it's at the bottom
    static void Restack()
    {
        var free = Scr.Area; double right = free.Right / Scr.K;
        double bottom = Math.Min(free.Bottom / Scr.K, Scr.B - 96) - Margin;
        for (int i = open.Count - 1; i >= 0; i--)
        {
            var c = open[i];
            c.Left = right - W - Margin;
            c.Top = bottom - c.ActualHeight;
            bottom = c.Top - Gap;
        }
    }
}

static class Notify
{
    public class Item { public uint Id; public string App, AppId, Title, Body; public Tuple<string, Action>[] Acts = new Tuple<string, Action>[0]; public Func<System.Windows.FrameworkElement> Art; }   // Acts: buttons on the card
    public static event Action<Item> Arrived;
    // Came since G-Notch started and still in Windows' list, for the numbers in the dock. UI thread only.
    public class Waiting { public uint Id; public string App, AppId; }
    public static readonly List<Waiting> Unread = new List<Waiting>(); public static event Action UnreadChanged;
    static void Count(List<Item> fresh)
    {
        int gone = Unread.RemoveAll(u => !seen.Contains(u.Id)); if (fresh != null) Unread.AddRange(fresh.Select(f => new Waiting { Id = f.Id, App = f.App, AppId = f.AppId }));
        if (gone > 0 || fresh != null && fresh.Count > 0) UnreadChanged.Each();
    }

    // a card from G-Notch itself (a file from your phone, a meeting, a download)
    public static void Own(string id, string title, string body, params Tuple<string, Action>[] acts) { if (Arrived != null) Arrived(new Item { App = "G-Notch", AppId = id, Title = title, Body = body ?? "", Acts = acts }); }

    // the same with a small living picture instead of a sign
    public static void Show(Func<System.Windows.FrameworkElement> art, string id, string title, string body, params Tuple<string, Action>[] acts) { if (Arrived != null) Arrived(new Item { App = "G-Notch", AppId = id, Title = title, Body = body ?? "", Art = art, Acts = acts }); }

    // The one-time code in a message ("482913 is your code"), or null. Only near a word that says so, and never prices, times, dates or phone numbers.
    static readonly System.Text.RegularExpressions.Regex Word = new System.Text.RegularExpressions.Regex(@"\b(code|otp|passcode|verification|verify|pin|password|kode|código|codigo|codice)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase),
        Digits = new System.Text.RegularExpressions.Regex(@"(?<![\d.,:/+$€£₹-])(?<!\b(?:rs|inr|usd|eur)\.?\s?)(?:\d{3}[ -]\d{3}|\d{4,8})(?![\d%]|[-.,:/]\d)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    internal static string CodeIn(string text)
    {
        string best = null; int near = 60;
        foreach (System.Text.RegularExpressions.Match w in Word.Matches(text ?? "")) foreach (System.Text.RegularExpressions.Match d in Digits.Matches(System.Text.RegularExpressions.Regex.Replace(text, @"\bG-(?=\d{6})", "  ")))
        { int gap = d.Index > w.Index ? d.Index - w.Index - w.Length : w.Index - d.Index - d.Length; if (gap < near) { near = gap; best = d.Value.Replace(" ", "").Replace("-", ""); } }
        return best;
    }
    static void WithCode(Item it)
    {
        string c = Settings.Bool("notch.codes", true) ? CodeIn(it.Title + " " + it.Body) : null; if (c == null) return;
        it.Acts = new[] { Tuple.Create<string, Action>("Copy " + c, () => { ClipHistory.Ignore = true; try { System.Windows.Clipboard.SetText(c); Osd.Show("\uE8C8", "Copied", -1); } catch (Exception) { } finally { ClipHistory.Ignore = false; } }) };   // not kept in the clipboard history
    }

    static readonly HashSet<uint> seen = new HashSet<uint>();
    static bool primed, busy;
    static volatile bool changed = true;
    static DateTime lastPoll;
    static EventLogWatcher watcher;   // kept alive for as long as Germu runs
    static UserNotificationListener listener;

    public static void Start()
    {
        // Reading the notification list makes Windows fetch and parse every notification in the notification centre
        // (~6% of a core every 1.5 s with 46 waiting). Windows logs event 3153 ("toast delivered") the moment one arrives,
        // so Germu reads the list only after that event, plus a slow safety check. (The notification database file
        // raises no change events, so it can't be watched.)
        try
        {
            var q = new EventLogQuery("Microsoft-Windows-PushNotification-Platform/Operational", PathType.LogName, "*[System[(EventID=3153 or EventID=3055)]]");
            watcher = new EventLogWatcher(q);
            watcher.EventRecordWritten += (s, e) => { if (e.EventRecord == null || e.EventRecord.Id != 3055 || Unread.Count > 0) changed = true; if (e.EventRecord != null) e.EventRecord.Dispose(); };   // 3055: some were cleared, which only the numbers in the dock care about
            watcher.Enabled = true;
        }
        catch (Exception e) { App.Log("notifications: no delivery events, polling every 1.5 s: " + e.Message); watcher = null; }
        Notch.Second += () =>
        {
            // shortcut: 60 s safety check in case Windows ever stores notifications elsewhere; switch to NotificationChanged if Germu gets a Store package
            if (busy || DateTime.Now - lastPoll < TimeSpan.FromSeconds(watcher == null ? 1.5 : changed ? 0 : 60)) return;   // a change during a read is kept for the next tick
            changed = false; lastPoll = DateTime.Now; Poll();
        };
        SyncDnd(); Settings.Changed += SyncDnd;
    }

    // shortcut: polls every 1.5 s, because the NotificationChanged event needs a Store package; switch if Germu ever gets one.
    static async void Poll()
    {
        if (busy || !Settings.Enabled || !Settings.NotifyOn) { primed = primed && Settings.Enabled && Settings.NotifyOn; return; }
        busy = true;
        try
        {
            // every call on a notification crosses into Windows' notification service (~20 ms a poll with a full
            // notification centre), so the whole read runs on a worker thread; only new ones come back to the UI
            var items = await System.Threading.Tasks.Task.Run(() => ReadNew());
            if (items != null && Arrived != null) foreach (var it in items) { WithCode(it); Arrived(it); } Count(items); SyncDnd();
        }
        catch (Exception e) { App.Log("notifications: " + (e is AggregateException ? e.InnerException.Message : e.Message)); }
        finally { busy = false; }
    }

    // worker thread: new notifications since the last poll, oldest first (null while not allowed or on the first poll)
    static List<Item> ReadNew()
    {
        if (listener == null)
        {
            listener = UserNotificationListener.Current;
            if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed) { App.Log("notifications: access " + listener.GetAccessStatus()); listener = null; access = -1; return null; }
            access = 1;
        }
        var list = WinRt.Run(listener.GetNotificationsAsync(NotificationKinds.Toast)).Result;
        var ids = new HashSet<uint>();
        var fresh = new List<UserNotification>();
        foreach (var n in list) { uint id = n.Id; ids.Add(id); if (!seen.Contains(id)) fresh.Add(n); }
        seen.IntersectWith(ids); seen.UnionWith(ids);
        if (!primed) { primed = true; return null; }   // ones already waiting when Germu starts (or is switched on) are not replayed
        return fresh.OrderBy(x => x.CreationTime).Select(Read).Where(it => it != null).ToList();
    }

    static Item Read(UserNotification n)
    {
        var binding = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
        var texts = binding == null ? new List<string>() : binding.GetTextElements().Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
        string app = "", id = "";
        try { app = n.AppInfo.DisplayInfo.DisplayName; id = n.AppInfo.AppUserModelId; } catch (Exception) { }
        if (texts.Count == 0 && app.Length == 0) return null;
        var it = Split(app, id, texts); it.Id = n.Id; return it;
    }

    // First text is the title, the rest is the message; an app that only sends one line gets its name as the title.
    public static Item Split(string app, string id, IList<string> texts)
    {
        if (texts.Count <= 1) return new Item { App = app, AppId = id, Title = app, Body = texts.Count == 1 ? texts[0] : "" };
        return new Item { App = app, AppId = id, Title = texts[0], Body = string.Join("  ", texts.Skip(1)) };
    }

    // Only one pop-up at a time: while the notch shows notifications, Windows' Do not disturb is on so its own banner
    // stays away; when Germu is switched off or quits, Do not disturb goes back off (only if Germu turned it on).
    // Windows has no public switch for it, so Germu presses the bell button in the notification centre (Win+N),
    // through Windows' accessibility interface, the same way a screen reader would. The panel flickers open for ~0.6 s.
    // shortcut: if you turn Do not disturb off by hand while Germu is on, you get both pop-ups until Germu next switches it.
    static readonly object dndLock = new object();
    static bool? dndWanted; static volatile int access;   // may G-Notch read the notifications? 0: not known yet, 1 yes, -1 no: then Windows has to go on showing them
    public static void SyncDnd()
    {
        bool want = Settings.Enabled && Settings.NotifyOn; if (want && access == 0) return; want = want && access > 0;
        if (dndWanted == want) return;
        dndWanted = want;
        if (!want && !Settings.Bool("dnd.ours", false)) return;   // you had it on yourself: leave it
        var t = new System.Threading.Thread(() => { lock (dndLock) SetDnd(want); }) { IsBackground = want };   // switching it off must finish even if Germu is closing
        t.SetApartmentState(System.Threading.ApartmentState.STA);
        t.Start();
    }

    // Called on quit: waits (up to 3 s) so Do not disturb is off before Germu closes.
    public static void DndOffNow()
    {
        dndWanted = false; if (!Settings.Bool("dnd.ours", false)) return;
        var t = new System.Threading.Thread(() => { lock (dndLock) SetDnd(false); });
        t.SetApartmentState(System.Threading.ApartmentState.STA);
        t.Start(); t.Join(3000);
    }

    static void SetDnd(bool on)
    {
        IntPtr was = Native.GetForegroundWindow(); var at = DateTime.Now; bool done = Switch(on); if (!on) return;
        // Windows lets no key through while an administrator's window (Task Manager) is in front: again when another one is. One miss would mean two pop-ups for everything until the next start
        for (int more = 0; !done && more < 3; more++) { IntPtr stuck = was; do { System.Threading.Thread.Sleep(2000); if (dndWanted != true) return; was = Native.GetForegroundWindow(); } while (was == stuck || was == IntPtr.Zero); at = DateTime.Now; done = Switch(on); }
       
        for (int i = 0; i < 40 && Native.GetForegroundWindow() != was; i++) System.Threading.Thread.Sleep(50); App.UI.BeginInvoke(new Action(() => ConfigWindow.Reclaim(was, at)));
    }
    // Esc closes the panel, but only when it is there: else it would go to the app you work in
    static void Leave(IntPtr was) { if (Native.GetForegroundWindow() != was) Native.PressKeys(0x1B); }
    static bool Switch(bool on)
    {
        IntPtr was = Native.GetForegroundWindow(); try
        {
            Native.PressKeys(0x5B, 0x4E);   // Win+N: the panel opens with its Do not disturb button focused
            System.Windows.Automation.AutomationElement btn = null;
            for (int i = 0; i < 40 && btn == null; i++)
            {
                System.Threading.Thread.Sleep(50);
                try { var f = System.Windows.Automation.AutomationElement.FocusedElement; if (f != null && f.Current.AutomationId == "DoNotDisturbButton") btn = f; else if (i % 10 == 9 && Native.GetForegroundWindow() != was) btn = System.Windows.Automation.AutomationElement.FromHandle(Native.GetForegroundWindow()).FindFirst(System.Windows.Automation.TreeScope.Descendants, new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.AutomationIdProperty, "DoNotDisturbButton")); }
                catch (Exception e) { if (i == 39) App.Log("do not disturb: " + e.Message); }   // Windows fails this now and then while the panel opens: the next try finds it
            }
            if (btn == null) { App.Log("do not disturb: button not found"); Leave(was); return false; }
            var t = (System.Windows.Automation.TogglePattern)btn.GetCurrentPattern(System.Windows.Automation.TogglePattern.Pattern);
            bool isOn = t.Current.ToggleState == System.Windows.Automation.ToggleState.On;
            if (on && !isOn) { t.Toggle(); App.UI.BeginInvoke(new Action(() => Settings.Set("dnd.ours", true))); }
            else if (!on && isOn) t.Toggle();
            if (!on) App.UI.BeginInvoke(new Action(() => Settings.Set("dnd.ours", false)));
            Leave(was); return true;
        }
        catch (Exception e) { App.Log("do not disturb: " + e.Message); Leave(was); return false; }
    }

    // Click: open the app that sent it; Windows' own alerts open the notification centre instead.
    public static void Open(Item it)
    {
        if (it.AppId != null && it.AppId.StartsWith("germu."))
        {
            if (it.AppId == "germu.phone" && System.IO.Directory.Exists(Phone.Folder)) System.Diagnostics.Process.Start("explorer.exe", "\"" + Phone.Folder + "\"");
            if (it.AppId == "germu.busy") App.Open(new BgApps());
            if (it.AppId == "germu.download") FileCell.Open(it.Title);
            return;
        }
        if (!string.IsNullOrEmpty(it.AppId) && !it.AppId.StartsWith("Windows.SystemToast", StringComparison.OrdinalIgnoreCase)) AppId.Launch(AppId.Key(it.AppId));
        else Native.PressKeys(0x5B, 0x4E);   // Win+N
    }
}
