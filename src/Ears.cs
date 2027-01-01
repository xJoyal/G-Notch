using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Listening for "Hey G-Notch". Whisper (whisper.cpp, on this PC) does it, and only while there is a voice: a small quick model looks for the name, a better one hears what is said after it. The last seconds of sound stay in memory and nowhere else.
sealed class Ears : IDisposable
{
    internal const int Rate = 16000, Piece = 800; const int Keep = Rate * 14;   // 50 ms at a time, the last 14 s
    readonly short[] ring = new short[Keep]; readonly object gate = new object(); readonly Queue<double> lately = new Queue<double>(); Thread mic, follow; volatile bool gone; long total, voiced, onset; int run; double high, before, floor = 60;
    long from = -1; bool open, first; int round, loud;   // open: listening without the name. first: the name is in this one
    public Action Named, Lost, Hushed; public Func<bool> Playing; public volatile bool Own; public Func<string, int> Over; /* Own: G-Notch is speaking. Over: what is heard meanwhile. 0: only itself, 1: "stop", 2: you have something else to say, 3: perhaps, if it is so again */ public Action<bool> Over_; /* it is so: only "stop"? */ public Func<string, bool> Known;   // Known: an order that needs no second opinion
    public Action<string> Live, Done; public Action<byte[], bool> Raw; /* dictation: the sound itself, and whether a voice is in it */ public Action<double> Level; public Action<string> Trace;

    // source: made-up sound for the tests, or null for the microphone
    public void Open(Action<Action<byte[]>> source)
    {
        string bad = null; var ready = new ManualResetEvent(false);
        mic = new Thread(() => { Native.Named("voice-ears"); try { if (source != null) { ready.Set(); source(Take); } else bad = Microphone(() => ready.Set()); } catch (Exception x) { App.Log("voice: " + x.Message); bad = "The microphone doesn't answer"; } finally { bool mine = gone; gone = true; ready.Set(); if (!mine && Lost != null) Lost(); } }) { IsBackground = true, Name = "voice-ears" };
        mic.Start(); ready.WaitOne(4000); if (bad != null) { gone = true; throw new InvalidOperationException(bad); } if (Raw != null) return; follow = new Thread(Follow) { IsBackground = true, Name = "voice-words" }; follow.Start();
    }
    public void Dispose() { gone = true; }
    // Windows' recogniser learns from all it hears and keeps that for good: hours of room noise made it worse day by day
    public static SpeechRecognitionEngine Engine(RecognizerInfo info) { var e = new SpeechRecognitionEngine(info); foreach (string x in new[] { "AdaptationOn", "PersistedBackgroundAdaptation" }) try { e.UpdateRecognizerSetting(x, 0); } catch (Exception y) { App.Log("voice, " + x + ": " + y.Message); } return e; }

    // ---- the sound ----
    void Take(byte[] b)
    {
        double sum = 0; int n = b.Length / 2; lock (gate)
        {
            for (int i = 0; i < n; i++) { short v = BitConverter.ToInt16(b, i * 2); ring[(int)(total % Keep)] = v; total++; high = .94 * (high + v - before); before = v; sum += high * high; }   // without the rumble of fans and desks
            double k = Math.Sqrt(sum / Math.Max(1, n)); lately.Enqueue(k); while (lately.Count > 80) lately.Dequeue(); if (lately.Count % 10 == 0 || lately.Count == 80) floor = lately.OrderBy(x => x).ElementAt(lately.Count / 5);
            if (k > floor * 1.8 + 12) { if (++run >= 2) { if (total - voiced > Rate * 6 / 10) { onset = total; loud = 0; } loud++; voiced = total; } } else run = 0; if (Level != null) Level(Math.Min(1, Math.Max(0, (k - floor) / (floor * 5 + 400)))); if (Raw != null) Raw(b, k > floor * 1.8 + 12);
        }
    }
    short[] Cut(long a, long b) { lock (gate) { a = Math.Max(Math.Max(0, a), total - Keep); b = Math.Min(b, total); var o = new short[Math.Max(0, b - a)]; for (int i = 0; i < o.Length; i++) o[i] = ring[(int)((a + i) % Keep)]; return o; } }

    // ---- what is said ----
    // listen without the name, or only for the name again
    public void Listen(bool on) { lock (gate) { if (on == open) return; open = on; round++; from = -1; voiced = 0; } }
    // what was said up to now doesn't count: it was doing something, or speaking itself
    public bool Hearing { get { lock (gate) return open && from >= 0; } }   // somebody is in the middle of a sentence
    public void Skip() { lock (gate) { from = -1; voiced = 0; run = 0; round++; } }
    // the PC's own songs and videos are no orders. Listening already: a short chime doesn't end it, a second of sound does
    // Stay: hands-free. It listens until it is told to stop; only over a song or a video it wants its name again, and then has 15 s
    public volatile bool Stay; int namedAt;
    int askedAt, heardAt, since_; bool Song()
    {
        if (Playing == null) return false; int now = Environment.TickCount; if (now - askedAt > 250) { askedAt = now; if (Playing()) { if (now - heardAt > 1500) since_ = now; heardAt = now; } }
        if (Stay) { bool over = heardAt != 0 && now - heardAt <= 1500 && now - since_ >= 1000; if (over && open && now - namedAt > 15000) Listen(false); else if (!over && !open) Listen(true); return false; }
        if (heardAt == 0 || now - heardAt > 1500) return false; if (!open) return true; if (now - since_ < 1000) return false; Listen(false); if (Hushed != null) Hushed(); return true;
    }
    // an order: in Hindi or Malayalam by tinyasr, else by Whisper. tinyasr writes each word in its own alphabet, so a sentence without a word in the other one is English, and Whisper spells that better
    string Words(Whisper w, short[] s, bool named, out double sure) { return Words(w, s, named, out sure, Trace, true); }
    internal static string Words(Whisper w, short[] s, bool named, out double sure, Action<string> Trace, bool order)
    {
        string t = Tongue.On ? Tongue.Hear(s, Tongue.Lang) : null; if (t == null) return w.Hear(s, out sure, order); if (Trace != null) Trace(Tongue.Lang + ": " + t);
        bool own = Tongue.Mixed(t); if (t.Length > 0 && (!own || Tongue.Foreign(t))) { string en = w.Hear(s, out sure, order); if (Trace != null) Trace("en: " + sure.ToString("0.00") + " " + en); if (!string.IsNullOrEmpty(en) && (own ? Tongue.English(t, en) : sure >= Least)) { if (own) sure = Math.Max(sure, -.3); return en; } }   /* two engines heard the same: sure enough */
        sure = t.Length > 0 ? 0 : -9; return named && t.Length > 0 ? "Hey G-Notch, " + Tongue.Unnamed(t) : t;
    }
    void Follow()
    {
        Native.Named("voice-words");
        string last = "", guess = "", was = "", found = ""; long over_ = 0, ownAt = -1; int maybe = 0; long tried = 0, looked = 0, heard = 0, late = 0; int mine = -1, bad = 0, misses = 0; bool steady = false, weak = false; while (!gone)
        {
            Thread.Sleep(open ? 30 : 60); if (Own && !Scribe.On)
            {
                // it hears itself too: the last 2.5 seconds, every 0.6, only for words it does not say
                long n; lock (gate) { n = total; if (ownAt < 0) { ownAt = n; maybe = 0; } if (n - ownAt < Rate * 12 / 10 || voiced < n - Rate || n - over_ < Rate * 6 / 10) continue; } over_ = n; double k; string t = Whisper.Quick.Hear(Cut(n - Rate * 25 / 10, n), out k); int what = t == null || k < -1.2 || Over == null ? 0 : Over(t); if (Trace != null) Trace((n / (double)Rate).ToString("0.0") + " s, over its own voice: " + what + ", " + k.ToString("0.00") + " " + t); maybe = what == 3 ? maybe + 1 : 0; if (what == 0 || what == 3 && maybe < 2) continue;
                lock (gate) { Own = false; open = true; first = false; round++; from = what == 1 ? -1 : Math.Max(0, n - Rate * 25 / 10); if (what == 1) { voiced = 0; run = 0; } } namedAt = Environment.TickCount; ownAt = -1; if (Over_ != null) Over_(what == 1); continue;
            }
            ownAt = -1; if (Scribe.On || Song()) { Whisper.Quick.Rest(); Whisper.Good.Rest(); Tongue.Rest(); lock (gate) { voiced = 0; run = 0; looked = total; } continue; } long a, end, now, since; bool one, enough; lock (gate)
            {
                if (from < 0 && open && voiced > 0 && voiced > total - Rate / 5) { from = Math.Max(0, voiced - Rate * 45 / 100); first = false; round++; }
                a = from; end = voiced; now = total; one = first; since = onset; enough = loud >= 4; if (mine != round) { mine = round; last = guess = was = found = ""; bad = 0; steady = weak = false; heard = a; tried = a; }
            }
            Whisper.Quick.Rest(); Whisper.Good.Rest(); Tongue.Rest(); if (open && a < 0) { looked = now; continue; }
            if (a < 0)
            {
                // the name? As long as somebody talks every 1.2 seconds, later every 2, and once at the end
                bool missed = late > 0 && end > late; if (!missed && (end == 0 || !enough || looked >= end + Rate / 5 || now - since < Rate * 7 / 10 || !(now - looked > Rate * (now - since > 20 * Rate ? 20 : 12) / 10 || now - end > Rate / 4))) continue;
                // people talk to each other: a longer piece every 2.5 seconds finds the name as well, for less than half the work
                if (now - looked > Rate * 8) misses = 0; bool chat = misses >= 5; if (chat && now - looked < Rate * 25 / 10) continue;
                long b = chat ? now - Rate * 36 / 10 : Math.Max(since - Rate * 4 / 10, now - Rate * 28 / 10); if (missed) b = Math.Max(late - Rate, now - Rate * 6); late = 0; double k = 0; bool yes = false; string n = ""; if (Tongue.On) { string own = Tongue.Hear(Cut(b, now), Tongue.Lang); if (Trace != null) Trace(Tongue.Lang + ", the name? " + own + " after " + (total - now) / 16 + " ms"); yes = own != null && (Tongue.Named(own) || HeyNotch.Named(own)); if (yes || own != null && Tongue.Mixed(own)) n = own; }   /* in another language Whisper misses the name and babbles for up to nine seconds: it is asked only about what sounds English */ if (n.Length == 0) n = Whisper.Quick.Hear(Cut(b, now), out k); looked = now; if (total - now > Rate * 3 / 2) late = now;   /* on some noises it babbles for seconds: what was said meanwhile is heard next */ if (n == null) { Thread.Sleep(3000); continue; }
                yes = yes || k >= Least && HeyNotch.Named(n); if (Trace != null) Trace((now / (double)Rate).ToString("0.0") + " s, the name? " + (yes ? "yes " : "no ") + k.ToString("0.00") + (yes ? ": " + n : "")); misses = yes ? 0 : misses + 1; if (!yes) continue;
                lock (gate) { if (mine != round) continue; open = first = true; from = Math.Max(0, b - (Tongue.On ? Rate / 2 : 0)); round++; } namedAt = Environment.TickCount; if (Named != null) Named(); continue;
            }
            double quiet = (now - Math.Max(end, a)) / (double)Rate, whole = (now - a) / (double)Rate; bool same = false, over = quiet > .6 || whole > 12, fresh = tried < end + Rate / 5; if (whole < .5) continue;
            if (fresh && !(steady || quiet > .2 || whole > 12))
            {
                // while you speak: the quick model writes along
                if (now - heard < Rate * 7 / 10) continue; double k; string g = Words(Whisper.Quick, Cut(a, now), one, out k); heard = now; if (g == null) continue; if (k < Least) g = ""; steady = g.Length > 0 && g == guess; guess = g;   // the same twice: that was all, even if there is noise after it
                lock (gate) if (mine != round) continue; if (g.Length > 0 && Live != null) Live(HeyNotch.Rest(g)); continue;
            }
            if (fresh)
            {
                // a pause: the quick model hears all of it. Only an order it is sure of counts
                double sure; string t = Words(Whisper.Quick, Cut(a, now), one, out sure); tried = now; if (Trace != null) Trace((now / (double)Rate).ToString("0.0") + " s, " + sure.ToString("0.00") + " quick: " + t); string rest = t == null ? "" : HeyNotch.Rest(t);
                bool name = t != null && HeyNotch.Named(t); weak = t == null || sure < (one && name && HeyNotch.Sure(rest) ? -.95 : -.5) || one && !name || !(one && rest.Length == 0) && (Known == null || !Known(rest)); last = weak ? "" : t; lock (gate) if (mine != round) continue; if (!weak && Live != null) Live(rest); if (weak && t != null && t == was && found.Length > 0) { last = found; weak = false; over = same = true; } was = t ?? "";   // the same words as before the good one answered: it was only a noise
                lock (gate) over = over || onset > Math.Max(end, a) || total - Math.Max(voiced, a) > Rate * 6 / 10;   // the pause came while it was thinking
                if (!over && (weak || !steady)) { steady = false; continue; }
            }
            else if (!over) continue;
            if (weak)
            {
                // you are done and it is still unsure: the good one, once. It takes 340 MB and a second
                double sure; string t = Words(Whisper.Good, Cut(a, now), one, out sure); weak = false; if (t == null) { lock (gate) if (mine == round) { from = -1; round++; } continue; }
                if (Trace != null) Trace((now / (double)Rate).ToString("0.0") + " s, " + sure.ToString("0.00") + " good: " + t); last = found = sure < Least ? "" : t; lock (gate) if (mine != round) continue;
                if (last.Length == 0) { if (++bad > 1) { lock (gate) { if (mine != round) continue; from = -1; voiced = 0; round++; } Thread.Sleep(800); Skip(); } continue; }   // noise, not words: no use to hear it again and again
                if (Live != null) Live(HeyNotch.Rest(last));
            }
            bool next; lock (gate) { next = onset > Math.Max(end, a) && voiced > end; if (mine != round || !next && !same && voiced > Math.Max(end, a) + Rate * 3 / 10 && whole < 12) continue; from = next ? Math.Max(0, onset - Rate * 45 / 100) : -1; if (!next) voiced = 0; first = false; round++; }   // you went on talking while it was thinking: all of it is heard again; after a pause it is the next sentence
            if (Done != null && last.Length > 0) Done(one && !HeyNotch.Named(last) ? "" : HeyNotch.Rest(last));   // the name wasn't in it after all: nothing is done
        }
    }
    const double Least = -.6;   // Whisper makes up words where there are none, and is less sure of those

    string Microphone(Action ready)
    {
        const int N = 8; int size = Marshal.SizeOf(typeof(HEADER)), next = 0, quiet = 0; IntPtr h; var f = new FORMAT { Tag = 1, Channels = 1, Rate = Rate, PerSecond = Rate * 2, Block = 2, Bits = 16 }; using (var full = new AutoResetEvent(false))
        {
            int bad = waveInOpen(out h, -1, ref f, full.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000); if (bad != 0) { App.Log("voice: microphone " + bad); return "No microphone found"; } var mem = Marshal.AllocHGlobal(N * (size + Piece * 2));
            try
            {
                for (int i = 0; i < N; i++) { Marshal.StructureToPtr(new HEADER { Data = mem + N * size + i * Piece * 2, Size = Piece * 2 }, mem + i * size, false); waveInPrepareHeader(h, mem + i * size, size); waveInAddBuffer(h, mem + i * size, size); }
                if (waveInStart(h) != 0) return "No microphone found"; ready(); while (!gone)
                {
                    if (!full.WaitOne(500) && ++quiet > 6) return "The microphone is gone";   // three seconds without a sound, not even silence
                    for (int k = 0; k < N; k++) { var head = mem + next * size; var x = (HEADER)Marshal.PtrToStructure(head, typeof(HEADER)); if ((x.Flags & 1) == 0) break; if (x.Got > 1) { quiet = 0; var b = new byte[x.Got & ~1]; Marshal.Copy(x.Data, b, 0, b.Length); Take(b); } Marshal.WriteInt32(head, Marshal.OffsetOf(typeof(HEADER), "Flags").ToInt32(), x.Flags & ~1); if (waveInAddBuffer(h, head, size) != 0) return "The microphone is gone"; next = (next + 1) % N; }
                }
                return null;
            }
            finally { waveInReset(h); for (int i = 0; i < N; i++) waveInUnprepareHeader(h, mem + i * size, size); waveInClose(h); Marshal.FreeHGlobal(mem); }
        }
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct FORMAT { public ushort Tag, Channels; public uint Rate, PerSecond; public ushort Block, Bits, Extra; }
    [StructLayout(LayoutKind.Sequential)] struct HEADER { public IntPtr Data; public int Size, Got; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }
    [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int device, ref FORMAT f, IntPtr told, IntPtr user, int flags);
    [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr head, int size);
    [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr head, int size);
    [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr head, int size);
    [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

}

// whisper.cpp's own little server, only for this PC (127.0.0.1): there while something is being said, gone a few seconds later, and always with G-Notch
sealed class Whisper
{
    static string Dir { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "whisper"); } }
    static string Exe { get { return Path.Combine(Dir, "whisper-server.exe"); } }
    static readonly string[] models = new[] { "ggml-base.en-q5_1.bin", "ggml-small.en-q5_1.bin" }.Select(n => Path.Combine(Dir, n)).ToArray();
    static string Pick(bool good) { return (good ? models.Reverse() : models).FirstOrDefault(File.Exists); }
    public static bool Here { get { return File.Exists(Exe) && Pick(true) != null; } }
    // the program from its makers' releases and the models from their page: these very files and no others
    static readonly string[][] parts = { new[] { "https://github.com/ggml-org/whisper.cpp/releases/download/v1.9.2/whisper-bin-x64.zip", "8194445", "49dcc16de826f20bd53d44f947a1ae49dfa81f86cad67a64d80820cb192d674a" }, new[] { "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.en-q5_1.bin", "59721011", "4baf70dd0d7c4247ba2b81fafd9c01005ac77c2f9ef064e00dcf195d0e2fdd2f" }, new[] { "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small.en-q5_1.bin", "190098681", "bfdff4894dcb76bbf647d56263ea2a96645423f1669176f4844a1bf8e478ad30" } };
    internal static long Size { get { return parts.Sum(x => long.Parse(x[1])); } }
    internal static async Task Fetch(Action<double> progress)
    {
        string tmp = Dir + ".new"; if (Directory.Exists(tmp)) Directory.Delete(tmp, true); Directory.CreateDirectory(tmp); long done = 0; try
        {
            foreach (var x in parts) { long size = long.Parse(x[1]); await Update.Get(x[0], size, x[2], Path.Combine(tmp, Path.GetFileName(x[0])), k => progress((done + k * size) / Size)); done += size; }
            await Task.Run(() =>
            {
                string zip = Path.Combine(tmp, "whisper-bin-x64.zip"); using (var z = System.IO.Compression.ZipFile.OpenRead(zip)) foreach (var e in z.Entries.Where(e => e.Name == "whisper-server.exe" || e.Name == "whisper.dll" || e.Name.StartsWith("ggml") && e.Name.EndsWith(".dll"))) System.IO.Compression.ZipFileExtensions.ExtractToFile(e, Path.Combine(tmp, e.Name), true);
                File.Delete(zip); if (Directory.Exists(Dir)) Directory.Delete(Dir, true); Directory.Move(tmp, Dir);   // there at once and whole, or not at all
            });
        }
        finally { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
    }
    public static readonly Whisper Quick = new Whisper(false, 3), Good = new Whisper(true, 6);   // the quick one runs whenever somebody talks in the room: with 3 threads 0.05 s slower than with 6, for 44% less work
    // words it is likely to hear, which it then spells right. In plain noise it repeats sentences from it, so while it looks for the name there is no whole "Hey G-Notch" in it
    const string Orders = "Volume up. Volume down. Set a timer for 10 minutes. Minimize. Close this window. Show numbers. What time is it? Search for shoes. Next song. Mute."; public static volatile string Apps = "Open Chrome, Spotify, YouTube.";   // for the quick one names only: with whole sentences it often said its own twice, for 2.5 s
    public static volatile string Names = "Hey G-Notch, open Chrome. ";
    readonly bool good; readonly int threads; Whisper(bool g, int t) { good = g; threads = t; }
    readonly object one = new object(); Process p; int port; DateTime used; static IntPtr job; static readonly object ties = new object();
    public bool Up()
    {
        lock (one)
        {
            used = DateTime.UtcNow; if (p != null && !p.HasExited) return true; if (!Here) return false; var other = good ? Quick : Good; lock (other.one) other.Down();   // never both in memory
            try
            {
                var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); l.Start(); port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop();
                p = Process.Start(new ProcessStartInfo(Exe, "-m \"" + Pick(good) + "\" --host 127.0.0.1 --port " + port + " -t " + Math.Max(2, Math.Min(threads, Environment.ProcessorCount / 2)) + " -nt -bs 1 -bo 1 -nf -sns -nlp") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Dir });
                lock (ties) if (job == IntPtr.Zero) job = Soak.Leash(); if (job != IntPtr.Zero) Soak.Tie(job, p.Handle);
                for (int i = 0; i < 200 && !p.HasExited; i++) { try { using (var c = new System.Net.Sockets.TcpClient()) { c.Connect(IPAddress.Loopback, port); return true; } } catch (System.Net.Sockets.SocketException) { Thread.Sleep(40); } }
            }
            catch (Exception e) { App.Log("whisper: " + e.Message); } Down(); return false;
        }
    }
    void Down() { var x = p; p = null; if (x == null) return; try { if (!x.HasExited) x.Kill(); x.Dispose(); } catch (Exception e) { App.Log("whisper: " + e.Message); } }
    public void Rest() { int stay = good ? 6 : 12; if (p == null || (DateTime.UtcNow - used).TotalSeconds < stay) return; lock (one) if ((DateTime.UtcNow - used).TotalSeconds >= stay) Down(); }
    public static void Stop() { foreach (var w in new[] { Quick, Good }) lock (w.one) w.Down(); }

    // null: it doesn't answer. sure: 0 is certain, -1 is a guess
    public string Hear(short[] s, out double sure, bool order = false)
    {
        sure = -9; if (!Up()) return null; try
        {
            const string edge = "----germu7f3a"; var m = new MemoryStream(); Action<string> t = x => { var b = Encoding.UTF8.GetBytes(x); m.Write(b, 0, b.Length); }; int len = s.Length * 2, ctx = Math.Min(1500, Math.Max(384, s.Length / 320 + 64));
            foreach (var x in new[] { new[] { "response_format", "verbose_json" }, new[] { "temperature", "0" }, new[] { "audio_ctx", ctx.ToString() }, new[] { "prompt", order ? (good ? Names + Orders : Apps) : "G-Notch, Germu, Chrome." } }) t("--" + edge + "\r\nContent-Disposition: form-data; name=\"" + x[0] + "\"\r\n\r\n" + x[1] + "\r\n");
            t("--" + edge + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"a.wav\"\r\nContent-Type: audio/wav\r\n\r\n"); var w = new BinaryWriter(m); w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + len); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Ears.Rate); w.Write(Ears.Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(len);
            var raw = new byte[len]; Buffer.BlockCopy(s, 0, raw, 0, len); w.Write(raw); w.Flush(); t("\r\n--" + edge + "--\r\n");
            var q = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/inference"); q.Proxy = null; q.Method = "POST"; q.Timeout = q.ReadWriteTimeout = 15000; q.ServicePoint.Expect100Continue = false; q.ContentType = "multipart/form-data; boundary=" + edge; q.ContentLength = m.Length; using (var o = q.GetRequestStream()) m.WriteTo(o);
            string j; using (var r = q.GetResponse()) using (var i = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) j = i.ReadToEnd(); used = DateTime.UtcNow;
            var d = (Dictionary<string, object>)new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(j); object seg; if (d.TryGetValue("segments", out seg)) foreach (Dictionary<string, object> x in (object[])seg) sure = Math.Max(sure, Convert.ToDouble(x["avg_logprob"]));
            return Regex.Replace(Regex.Replace(Regex.Replace((string)d["text"], @"\[[^\]]*\]|\([^)]*\)|[*♪]", " "), @"\s+", " ").Trim(), @"^((?:\S+ ){2,}\S+[.!?])(?: \1)+$", "$1", RegexOptions.IgnoreCase);   // now and then it writes a whole sentence twice
        }
        catch (Exception e) { App.Log("whisper: " + e.Message); lock (one) Down(); return null; }
    }
}
