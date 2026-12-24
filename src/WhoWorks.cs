using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows.Threading;

// For finding what to make cheaper: which jobs of the drawing thread took how long, written to the log. Only with "trace".
static class WhoWorks
{
    public static void Look(int seconds)
    {
        var d = Dispatcher.CurrentDispatcher; var name = typeof(DispatcherOperation).GetField("_method", BindingFlags.NonPublic | BindingFlags.Instance); var args = typeof(DispatcherOperation).GetField("_args", BindingFlags.NonPublic | BindingFlags.Instance);
        var all = new Dictionary<string, double[]>(); var open = new Stack<Tuple<DispatcherOperation, long>>(); var whole = Process.GetCurrentProcess().TotalProcessorTime; Func<DispatcherOperation, string> who = o => { var m = name == null ? null : name.GetValue(o) as Delegate; if (m == null) return "?"; var t = (m.Target as DispatcherTimer) ?? (args == null ? null : args.GetValue(o) as DispatcherTimer); if (t != null) { var f = typeof(DispatcherTimer).GetField("Tick", BindingFlags.NonPublic | BindingFlags.Instance); var h = f == null ? null : f.GetValue(t) as Delegate; if (h != null) m = h; return "timer " + t.Interval.TotalMilliseconds + " ms " + m.Method.DeclaringType + "." + m.Method.Name; } return m.Method.DeclaringType + "." + m.Method.Name; };
        DispatcherHookEventHandler begin = (s, e) => open.Push(Tuple.Create(e.Operation, Stopwatch.GetTimestamp())), end = (s, e) => { while (open.Count > 0) { var o = open.Pop(); if (o.Item1 != e.Operation) continue; string k = who(o.Item1); double[] v; if (!all.TryGetValue(k, out v)) all[k] = v = new double[2]; v[0] += (Stopwatch.GetTimestamp() - o.Item2) * 1000.0 / Stopwatch.Frequency; v[1]++; break; } };
        d.Hooks.OperationStarted += begin; d.Hooks.OperationCompleted += end; var stop = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        stop.Tick += (s, e) => { stop.Stop(); d.Hooks.OperationStarted -= begin; d.Hooks.OperationCompleted -= end; App.Log("who works: " + (Process.GetCurrentProcess().TotalProcessorTime - whole).TotalMilliseconds.ToString("0") + " ms of processor in " + seconds + " s" + string.Concat(all.OrderByDescending(x => x.Value[0]).Take(14).Select(x => "\r\n   " + x.Value[0].ToString("0.0") + " ms in " + x.Value[1] + " x " + x.Key))); }; stop.Start();
    }
}
