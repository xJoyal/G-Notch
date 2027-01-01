using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Threading;

// For finding what to make cheaper: which jobs of the drawing thread took how long, written to the log. With "trace", and by itself when much is used (Freezes.Hungry).
static class WhoWorks
{
    [DllImport("kernel32.dll")] static extern IntPtr OpenThread(uint access, bool inherit, int id); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll")] static extern int GetThreadDescription(IntPtr h, out IntPtr text); [DllImport("ntdll.dll")] static extern int NtQueryInformationThread(IntPtr h, int kind, out IntPtr value, int size, IntPtr got);
    internal static Dictionary<int, double> Threads() { var all = new Dictionary<int, double>(); using (var me = Process.GetCurrentProcess()) foreach (ProcessThread t in me.Threads) try { all[t.Id] = t.TotalProcessorTime.TotalMilliseconds; } catch (Exception) { } return all; }   // one may end meanwhile
    // its name, or else the file its work began in: wpfgfx draws, clr is .NET's own or a thread without a name
    internal static string Thread(int id)
    {
        IntPtr h = OpenThread(0x40, false, id), p; if (h == IntPtr.Zero) return "?";
        try
        {
            if (GetThreadDescription(h, out p) >= 0) { string s = Marshal.PtrToStringUni(p); Marshal.FreeHGlobal(p); if (!string.IsNullOrEmpty(s)) return s; }
            if (NtQueryInformationThread(h, 9, out p, IntPtr.Size, IntPtr.Zero) == 0) using (var me = Process.GetCurrentProcess()) foreach (ProcessModule m in me.Modules) if (p.ToInt64() >= m.BaseAddress.ToInt64() && p.ToInt64() < m.BaseAddress.ToInt64() + m.ModuleMemorySize) return m.ModuleName;
        }
        catch (Exception) { } finally { CloseHandle(h); } return "?";
    }
    internal static string Busiest(Dictionary<int, double> was) { double x; return string.Join(", ", Threads().Select(t => Tuple.Create(t.Key, t.Value - (was.TryGetValue(t.Key, out x) ? x : 0))).Where(t => t.Item2 >= 15).OrderByDescending(t => t.Item2).Take(8).Select(t => t.Item2.ToString("0") + " ms " + Thread(t.Item1))); }
    public static void Look(int seconds)
    {
        var threads = Threads(); Native.Named("window");
        var d = Dispatcher.CurrentDispatcher; var name = typeof(DispatcherOperation).GetField("_method", BindingFlags.NonPublic | BindingFlags.Instance); var args = typeof(DispatcherOperation).GetField("_args", BindingFlags.NonPublic | BindingFlags.Instance);
        var all = new Dictionary<string, double[]>(); var open = new Stack<Tuple<DispatcherOperation, long>>(); var whole = Process.GetCurrentProcess().TotalProcessorTime; Func<DispatcherOperation, string> who = o => { var m = name == null ? null : name.GetValue(o) as Delegate; if (m == null) return "?"; var t = (m.Target as System.Windows.Threading.DispatcherTimer) ?? (args == null ? null : args.GetValue(o) as System.Windows.Threading.DispatcherTimer); if (t != null) { var h = DispatcherTimer.Of(t); if (h != null) m = h; return "timer " + t.Interval.TotalMilliseconds + " ms " + m.Method.DeclaringType + "." + m.Method.Name; } return m.Method.DeclaringType + "." + m.Method.Name; };
        DispatcherHookEventHandler begin = (s, e) => open.Push(Tuple.Create(e.Operation, Stopwatch.GetTimestamp())), end = (s, e) => { while (open.Count > 0) { var o = open.Pop(); if (o.Item1 != e.Operation) continue; string k = who(o.Item1); double[] v; if (!all.TryGetValue(k, out v)) all[k] = v = new double[2]; v[0] += (Stopwatch.GetTimestamp() - o.Item2) * 1000.0 / Stopwatch.Frequency; v[1]++; break; } };
        d.Hooks.OperationStarted += begin; d.Hooks.OperationCompleted += end; var stop = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        stop.Tick += (s, e) => { stop.Stop(); d.Hooks.OperationStarted -= begin; d.Hooks.OperationCompleted -= end; App.Log("who works: " + (Process.GetCurrentProcess().TotalProcessorTime - whole).TotalMilliseconds.ToString("0") + " ms of processor in " + seconds + " s\r\n   threads: " + Busiest(threads) + string.Concat(all.OrderByDescending(x => x.Value[0]).Take(14).Select(x => "\r\n   " + x.Value[0].ToString("0.0") + " ms in " + x.Value[1] + " x " + x.Key))); }; stop.Start();
    }
}
