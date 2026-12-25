using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Threading;

// Writes into the log what kept the notch from answering for more than half a second, so that a freeze can be found afterwards.
static class Freezes
{
    const double Long = 500; static readonly Stack<long> at = new Stack<long>(); static bool pumped; static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTime> told = new System.Collections.Concurrent.ConcurrentDictionary<string, DateTime>(); static DateTime quiet;
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic; static readonly FieldInfo method = typeof(DispatcherOperation).GetField("_method", Any);
    internal static event Action<string> Found;
    public static void Start() { quiet = DateTime.UtcNow.AddSeconds(20); Watch(Dispatcher.CurrentDispatcher); }   // the start has a trace of its own
    static void Watch(Dispatcher ui)
    {
        ui.Hooks.OperationStarted += (s, e) => { at.Push(Stopwatch.GetTimestamp()); pumped = false; };
        ui.Hooks.OperationCompleted += (s, e) => { if (at.Count == 0) return; double ms = (Stopwatch.GetTimestamp() - at.Pop()) * 1000.0 / Stopwatch.Frequency; if (!pumped && ms > Long && ms < 30000) Tell(Name(e.Operation), ms); pumped = at.Count > 0; };   // one that let others run meanwhile, a drag or a menu, froze nothing
    }
    // one listener of an event, begun at that time
    internal static void Took(Delegate one, long from) { double ms = (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency; if (ms > Long && ms < 30000) Tell(Full(one), ms); }
    static void Tell(string name, double ms)
    {
        DateTime was; if (DateTime.UtcNow < quiet || told.TryGetValue(name, out was) && DateTime.UtcNow - was < TimeSpan.FromMinutes(10)) return; told[name] = DateTime.UtcNow;
        string say = "froze for " + (int)ms + " ms: " + name; App.Log(say); var f = Found; if (f != null) f(say);
    }
    static string Name(DispatcherOperation o)
    {
        try
        {
            var d = method == null ? null : method.GetValue(o) as Delegate; if (d == null) return o.Priority.ToString(); var inner = DispatcherTimer.Of(d.Target); if (inner != null) { var all = new List<string>(); foreach (var one in inner.GetInvocationList()) all.Add(Full(one)); return "timer " + string.Join(", ", all); } return Full(d) + " (" + o.Priority + ")";
        }
        catch (Exception) { return o.Priority.ToString(); }
    }
    static string Full(Delegate d) { return (d.Method.DeclaringType == null ? "" : d.Method.DeclaringType.FullName + ".") + d.Method.Name; }

    internal static void Test(Action<string, bool> check)
    {
        var ui = Dispatcher.CurrentDispatcher; Watch(ui); string heard = ""; Action<string> on = s => heard += s; Found += on; ui.BeginInvoke(new Action(Slowly)); Soak.Pump(700); string first = heard; ui.BeginInvoke(new Action(() => Soak.Pump(600))); Soak.Pump(800); Found -= on;
        check("freezes: work that blocks is written down with its name, waiting is not (" + first + ")", first.Contains("Freezes.Slowly") && heard == first);
    }
    static void Slowly() { System.Threading.Thread.Sleep(560); }
}
