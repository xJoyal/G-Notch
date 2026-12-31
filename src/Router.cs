using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

// Your own AI for what the voice control doesn't know: any address that speaks the "chat completions" language of OpenAI
// (OpenRouter, LiteLLM, Ollama, LM Studio and most others). Only the words go there. It answers in words, or names orders
// G-Notch has anyway; it can start nothing else.
static class Router
{
    public class Reply { public string Say = "", Do = ""; }
    class Problem : Exception { public Problem(string m) : base(m) { } }
    static string KeyFile { get { return Path.Combine(Settings.DataDir, "router.key"); } }
    static readonly byte[] salt = Encoding.ASCII.GetBytes("G-Notch router");

    public static string Address { get { return Settings.Get("ai.url", ""); } }
    public static bool On { get { return Address.Length > 0; } }
    // the key is locked with your Windows account, and never in the settings file
    static string Key { get { try { return File.Exists(KeyFile) ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(KeyFile), salt, DataProtectionScope.CurrentUser)) : ""; } catch (Exception e) { App.Log("router: the key can't be read, " + e.GetType().Name); return ""; } } }
    static void Keep(string key) { key = key.Trim(); if (key.Length == 0) File.Delete(KeyFile); else File.WriteAllBytes(KeyFile, ProtectedData.Protect(Encoding.UTF8.GetBytes(key), salt, DataProtectionScope.CurrentUser)); }

    // what was typed as a base address, or null with the reason. Without https the key and your words could be read on the way: only for this PC and the home network
    internal static string Tidy(string s, out string why)
    {
        why = null; s = s.Trim().TrimEnd('/'); if (s.Length == 0) return ""; if (Regex.IsMatch(s, "^[a-z]+:$", RegexOptions.IgnoreCase)) { why = "This is not a web address"; return null; }
        if (!s.Contains("://")) s = (Regex.IsMatch(s, @"^(localhost|127\.|192\.168\.|10\.|172\.(1[6-9]|2\d|3[01])\.)") ? "http://" : "https://") + s;
        s = Regex.Replace(s, "/chat/completions$", "", RegexOptions.IgnoreCase); Uri u; if (!Uri.TryCreate(s, UriKind.Absolute, out u) || u.Host.Length == 0 || u.Scheme != "http" && u.Scheme != "https" || u.Query.Length > 0 || u.UserInfo.Length > 0) { why = "This is not a web address"; return null; }
        if (u.Scheme == "http" && !Near(u)) { why = "It has to start with https://"; return null; } return s;
    }
    static bool Near(Uri u)
    {
        if (u.IsLoopback) return true; IPAddress a; if (!IPAddress.TryParse(u.Host, out a)) return false; var b = a.GetAddressBytes(); return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32);
    }

    static string Task_ { get { return "You are the voice assistant of G-Notch, a Windows app. The user said something it did not understand; speech recognition may have misheard a word. Answer with one JSON object only: {\"say\": \"...\", \"do\": \"...\"}. \"do\" is one or more of the orders below in their exact wording, joined by \" then \", or empty. \"say\" is a short answer in the user's language, at most 30 words, plain text; leave it empty when \"do\" says it all. Never claim to have done something that is not in \"do\". Orders, by example: " + string.Join(" ", HeyNotch.Ideas.Select(x => x[1])) + " Now it is " + DateTime.Now.ToString("dddd d MMMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) + "."; } }
    internal static string Body(string model, string system, string words)
    {
        var d = new Dictionary<string, object>(); if (model.Length > 0) d["model"] = model; d["messages"] = new[] { new { role = "system", content = system }, new { role = "user", content = words } }; d["stream"] = false; return new JavaScriptSerializer().Serialize(d);
    }
    // the answer out of what came back. Models put words, or ```json, around it; one that only talks is fine too
    static string Content(string json)
    {
        var d = new JavaScriptSerializer { MaxJsonLength = 1 << 20 }.DeserializeObject(json) as Dictionary<string, object>; object o; if (d == null || !d.TryGetValue("choices", out o) || !(o is object[]) || ((object[])o).Length == 0) throw new Problem("The router sent no answer");
        var m = Under(((object[])o)[0], "message") as Dictionary<string, object>; object c = Under(m, "content"); string t = c as string ?? (c is object[] ? string.Concat(((object[])c).Select(x => Under(x, "text") as string)) : "") ?? ""; t = Regex.Replace(t, "(?s)<think>.*?</think>", "").Trim();
        if (t.Length == 0) throw new Problem("The router sent an empty answer"); return t;
    }
    internal static Reply Read(string json) { return Split(Content(json)); }
    static Reply Split(string t)
    {
        int a = t.IndexOf('{'), b = t.LastIndexOf('}'); if (a >= 0 && b > a) try { var r = new JavaScriptSerializer().DeserializeObject(t.Substring(a, b - a + 1)) as Dictionary<string, object>; if (r != null && (r.ContainsKey("say") || r.ContainsKey("do"))) return new Reply { Say = Line(Under(r, "say")), Do = Line(Under(r, "do")) }; } catch (ArgumentException) { }
        return new Reply { Say = Line(t) };
    }
    static object Under(object d, string key) { object o; var x = d as Dictionary<string, object>; return x != null && x.TryGetValue(key, out o) ? o : null; }
    internal static string Line(object o) { string s = Regex.Replace(o as string ?? "", @"[\s*`#]+", " ").Trim(); return s.Length > 280 ? s.Substring(0, 279) + "\u2026" : s; }

    public static Task<Reply> Ask(string words) { string url = Address, model = Settings.Get("ai.model", ""), key = Key, about = Task_; return Task.Run(() => Send(url, key, Body(model, about, words))); }
    // the same address for something else to ask: the bare answer
    public static Task<string> Raw(string about, string words, int ms) { string url = Address, model = Settings.Get("ai.model", ""), key = Key; return Task.Run(() => Post(url, key, Body(model, about, words), ms)); }
    internal static Reply Send(string url, string key, string body) { return Split(Post(url, key, body, 25000)); }
    static string Post(string url, string key, string body, int ms)
    {
        var q = (HttpWebRequest)WebRequest.Create(url + "/chat/completions"); q.Method = "POST"; q.ContentType = "application/json"; q.UserAgent = "G-Notch"; q.Timeout = q.ReadWriteTimeout = ms; q.ServicePoint.Expect100Continue = false;
        q.AllowAutoRedirect = false;   // the key goes to the address you typed and nowhere else
        try
        {
            if (key.Length > 0) q.Headers["Authorization"] = "Bearer " + key; var b = Encoding.UTF8.GetBytes(body); using (var o = q.GetRequestStream()) o.Write(b, 0, b.Length);
            using (var r = (HttpWebResponse)q.GetResponse()) { if ((int)r.StatusCode >= 300) throw new Problem("The router sends to another address: type that one"); return Content(Text(r)); }
        }
        catch (WebException e)
        {
            var r = e.Response as HttpWebResponse; if (r == null) throw new Problem(e.Status == WebExceptionStatus.Timeout ? "The router takes too long" : "The router can't be reached"); int code = (int)r.StatusCode; App.Log("router: " + code); string more = ""; using (r) try { var d = new JavaScriptSerializer().DeserializeObject(Text(r)); object x = Under(d, "error") ?? Under(d, "message") ?? Under(d, "detail"); more = Line(x as string ?? Under(x, "message")); } catch (Exception) { }
            if (more.Length > 110) more = more.Substring(0, 109) + "\u2026"; throw new Problem(code == 401 || code == 403 ? "The router doesn't accept the API key" : code == 404 ? "Nothing there: check the base URL and the model" : code == 402 ? "No credit left at the router" : code == 429 ? "The router says: too many requests" : more.Length > 0 ? more : "The router answers with error " + code);
        }
        catch (ArgumentException) { throw new Problem(key.Any(c => c < 33 || c > 126) ? "The API key has a character that can't be in one" : "The router's answer can't be read"); }
        catch (IOException) { throw new Problem("The connection to the router broke off"); }
    }
    static string Text(WebResponse r)
    {
        using (var s = r.GetResponseStream()) { var m = new MemoryStream(); var b = new byte[8192]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > 1 << 20) throw new Problem("The router's answer is too long"); } return Encoding.UTF8.GetString(m.ToArray()); }
    }
    public static string Why(Exception e) { if (e is Problem) return e.Message; App.Log("router: " + e.GetType().Name); return "That did not work"; }

    // ---- its part of the Voice page ----
    public static void Page(StackPanel p)
    {
        p.Children.Add(Set.Head("Your own AI")); var c = Set.Card(p); var says = Set.T(On ? "In use" : "Not set up", 12.5, false, Skin.Soft); says.VerticalAlignment = VerticalAlignment.Center; says.MaxWidth = 300; says.Margin = new Thickness(0, 0, 10, 0);
        var url = Set.Input("https://openrouter.ai/api/v1", Address, 270); var ub = Set.Box(url); ub.MaxLength = 300; Set.Row(c, "Base URL", "Of your router or AI service. Anything that works like OpenAI's: OpenRouter, LiteLLM, Ollama, LM Studio. Empty: off.", url);
        var key = Set.Secret(File.Exists(KeyFile) ? "Saved" : "sk-\u2026", 270); var kb = (PasswordBox)key.Tag; kb.MaxLength = 1000; Border forget = null; forget = Set.Button("Forget", () => { Keep(""); kb.Clear(); forget.Visibility = Visibility.Collapsed; says.Text = "The key is deleted"; }); forget.Margin = new Thickness(8, 0, 0, 0); forget.Visibility = File.Exists(KeyFile) ? Visibility.Visible : Visibility.Collapsed;
        Set.Row(c, "API key", "Locked with your Windows account, on this PC only. One on this PC, like Ollama, needs none.", new StackPanel { Orientation = Orientation.Horizontal, Children = { key, forget } });
        var model = Set.Input("Optional", Settings.Get("ai.model", ""), 270); var mb = Set.Box(model); mb.MaxLength = 200; Set.Row(c, "Model", "Its name or ID at the router. Empty: the router chooses, if it can.", model);
        Func<bool> keep = () =>
        {
            string why, a = Tidy(ub.Text, out why); if (a == null) { says.Text = why; return false; } if (a != Address) Settings.Set("ai.url", a); if (ub.Text != a) ub.Text = a; string m = mb.Text.Trim(); if (m != Settings.Get("ai.model", "")) Settings.Set("ai.model", m);
            if (kb.Password.Trim().Length > 0) try { Keep(kb.Password); kb.Clear(); forget.Visibility = Visibility.Visible; } catch (Exception e) { App.Log("router: " + e.Message); says.Text = "The key can't be saved"; return false; }
            says.Text = On ? "Saved" : "Off"; return true;
        };
        foreach (Control x in new Control[] { ub, kb, mb }) { x.LostKeyboardFocus += (s, e) => { if (ub.Text.Trim() != Address || kb.Password.Length > 0 || mb.Text.Trim() != Settings.Get("ai.model", "")) keep(); }; x.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) keep(); }; }
        bool busy = false; var test = Set.Button("Test", async () =>
        {
            if (busy || !keep()) return; if (!On) { says.Text = "Type a base URL first"; return; } busy = true; says.Text = "Asking\u2026"; var w = System.Diagnostics.Stopwatch.StartNew(); try { await Ask("Say hello in three words."); says.Text = "It works, " + (w.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s"; } catch (Exception e) { says.Text = Why(e); } finally { busy = false; }
        }, true); test.Margin = new Thickness(0);
        Set.Row(c, "Try it", "Asks it one short question.", new StackPanel { Orientation = Orientation.Horizontal, Children = { says, test } });
        Set.SwitchRow(c, "Let it see and use the window in front", "For what G-Notch can't do itself: \u201CReply that I'm late\u201D, \u201CWhat does this page say?\u201D. Your AI gets the text and buttons of the window in front, step by step, never what is in a password field. Before it sends, buys, deletes or agrees to anything, G-Notch asks you.", "ai.screen", Settings.Bool("ai.screen", false));
        p.Children.Add(Set.Note("G-Notch does what it knows by itself, as before. Only what it doesn't know goes to this address: the words, never the sound or your files, and your screen only with the switch above. In hands-free mode that is everything said near the microphone that isn't an order. The AI can answer, or use the orders below. Your service may charge for it."));
    }

    internal static void Test(Action<string, bool> check)
    {
        string why; check("router: the base address as people type it", Tidy(" https://openrouter.ai/api/v1/ ", out why) == "https://openrouter.ai/api/v1" && Tidy("https://a.b/v1/chat/completions", out why) == "https://a.b/v1" && Tidy("openrouter.ai/api/v1", out why) == "https://openrouter.ai/api/v1" && Tidy("localhost:11434/v1", out why) == "http://localhost:11434/v1" && Tidy("", out why) == "" && Tidy("http://192.168.1.5:4000", out why) != null);
        check("router: no key over an open line, and no nonsense", new[] { "http://example.com/v1", "http://172.40.0.1/v1", "ftp://a.b", "https://", "https://me:pw@a.b/v1", "file:///c:/x" }.All(x => Tidy(x, out why) == null && why != null));
        Func<string, string> r = t => { var a = Read(new JavaScriptSerializer().Serialize(new { choices = new[] { new { message = new { content = t } } } })); return a.Say + "|" + a.Do; };
        check("router: its answer, with or without wrapping", r("{\"say\":\"Hi\",\"do\":\"open chrome\"}") == "Hi|open chrome" && r("```json\n{\"do\": \"mute\"}\n```") == "|mute" && r("<think>{\"do\":\"x\"}</think> Just **words**") == "Just words|" && r("{\"say\": null, \"do\": \"volume up\"}") == "|volume up" && Body("", "s", "w").IndexOf("model") < 0 && Body("a/b", "s", "w").Contains("\"model\":\"a/b\""));
        string got = null; int code = 200, asked = 0; string back = "{\"choices\":[{\"message\":{\"content\":\"{\\\"say\\\":\\\"\u0928\u092E\u0938\u094D\u0924\u0947\\\",\\\"do\\\":\\\"\\\"}\"}}]}"; Http h = null; int port = 0; for (int i = 0; i < 20 && h == null; i++) try { var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); l.Start(); port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); h = new Http(IPAddress.Loopback, port, "router test", (q, a) => { asked++; string k; q.Head.TryGetValue("Authorization", out k); got = q.Method + " " + q.Path + " " + k + " " + q.Text(); var x = Http.Res.Of(back, "application/json"); x.Code = code; if (code == 302) x.Extra = "Location: http://127.0.0.1:" + port + "/other\r\n"; return x; }); } catch (System.Net.Sockets.SocketException) { }
        Func<string> send = () => { try { var a = Send("http://127.0.0.1:" + port + "/v1", "k-1", Body("m", "s", "hello")); return a.Say; } catch (Exception e) { return "! " + Why(e); } };
        try { string ok = send(); check("router: asks the right place, with the key, and reads other scripts", ok == "\u0928\u092E\u0938\u094D\u0924\u0947" && got.Contains("/v1/chat/completions Bearer k-1 {") && got.StartsWith("POST")); code = 401; string no = send(); code = 400; back = "{\"error\":{\"message\":\"model is required\"}}"; string need = send(); code = 302; asked = 0; string moved = send(); check("router: says what is wrong, and never takes the key to another address (" + no + ", " + need + ", " + moved + ")", no.Contains("API key") && need == "! model is required" && moved.Contains("another address") && asked == 1); }
        finally { h.Stop(); }
        { var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); l.Start(); port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); } check("router: nobody there", Regex.IsMatch(send(), "reached|too long"));
        bool had = File.Exists(KeyFile); if (!had) { Keep("sk-test"); bool there = Key == "sk-test" && !Encoding.UTF8.GetString(File.ReadAllBytes(KeyFile)).Contains("sk-test"); Keep(""); check("router: the key is locked on the disk, and gone when deleted", there && !File.Exists(KeyFile) && Key == ""); }
    }
}
