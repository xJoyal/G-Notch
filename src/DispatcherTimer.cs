using System;
using System.Collections.Generic;
using System.Windows.Threading;

// Windows' own timer stays dead for good when what it does fails once: it only winds itself up again after a tick that went well.
// This one says so in the log and goes on. It has the same name, so every timer in the app is one of these.
sealed class DispatcherTimer
{
    readonly System.Windows.Threading.DispatcherTimer t; static readonly Dictionary<string, DateTime> told = new Dictionary<string, DateTime>();
    public event EventHandler Tick;
    public DispatcherTimer(DispatcherPriority p = DispatcherPriority.Background) { t = new System.Windows.Threading.DispatcherTimer(p) { Tag = this }; t.Tick += (s, e) => { var h = Tick; if (h == null) return; foreach (EventHandler one in h.GetInvocationList()) try { one(this, e); } catch (Exception x) { Tell(x); } }; }
    public TimeSpan Interval { get { return t.Interval; } set { t.Interval = value; } }
    public bool IsEnabled { get { return t.IsEnabled; } set { t.IsEnabled = value; } }
    public object Tag { get; set; }
    public void Start() { t.Start(); }
    public void Stop() { t.Stop(); }
    internal static Delegate Of(object windows) { var w = windows as System.Windows.Threading.DispatcherTimer; var me = w == null ? null : w.Tag as DispatcherTimer; return me == null ? null : me.Tick; }   // for the tests that ask who is at work
    internal static void Tell(Exception x) { string key = x.GetType().Name + x.StackTrace; DateTime at; if (told.TryGetValue(key, out at) && DateTime.UtcNow - at < TimeSpan.FromMinutes(10)) return; if (told.Count > 200) told.Clear(); told[key] = DateTime.UtcNow; App.Log("went on after: " + x); }   // the same one at most every ten minutes
}

static class Calls
{
    // tells everyone who listens, also when one of them fails: with a plain call the others behind it in the line would hear nothing
    public static void Each(this Action all) { if (all == null) return; foreach (Action one in all.GetInvocationList()) { long t = System.Diagnostics.Stopwatch.GetTimestamp(); try { one(); } catch (Exception x) { DispatcherTimer.Tell(x); } Freezes.Took(one, t); } }
}
