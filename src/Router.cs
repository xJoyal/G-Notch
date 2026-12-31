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
    class Problem : Exception { public int Code; public Problem(string m, int code = 0) : base(m) { Code = code; } }
    // the ones you saved. The one in use is also in the settings: ai.now, ai.url, ai.model
    internal class Route { public string Id = "", Name = "", Url = "", Model = ""; }
    static List<Route> all; static string ListFile { get { return Path.Combine(Settings.DataDir, "routers.txt"); } }
    internal static List<Route> All
    {
        get
        {
            if (all != null) return all; try { all = File.Exists(ListFile) ? Parse(File.ReadAllLines(ListFile)) : new List<Route>(); } catch (IOException e) { App.Log("routers: " + e.Message); return new List<Route>(); }
            if (all.Count == 0 && On) all.Add(new Route { Id = Settings.Get("ai.now", ""), Name = Called(Address), Url = Address, Model = Settings.Get("ai.model", "") }); return all;   // from the time when there was only one
        }
    }
    internal static List<Route> Parse(IEnumerable<string> lines) { return lines.Select(l => l.Split('\t')).Where(p => p.Length == 4 && p[2].Length > 0 && Regex.IsMatch(p[0], "^[a-z0-9]*$")).Select(p => new Route { Id = p[0], Name = p[1], Url = p[2], Model = p[3] }).GroupBy(x => x.Id).Select(g => g.First()).ToList(); }
    internal static string Line_(Route r) { return string.Join("\t", new[] { r.Id, r.Name, r.Url, r.Model }.Select(x => Regex.Replace(x, @"[\t\r\n]", " "))); }
    static void Write() { Settings.Write(ListFile, All.Select(Line_)); }
    internal static string Name_ { get { var r = All.FirstOrDefault(InUse); return r != null && r.Name.Length > 0 ? r.Name : Called(Address); } }
    internal static string Slow(string name, int seconds) { return seconds < 4 ? null : "Waiting for " + name + ", " + seconds + " s"; }
    static bool InUse(Route r) { return On && r.Id == Settings.Get("ai.now", ""); }
    static void Use(Route r) { Settings.Set("ai.now", r.Id); Settings.Set("ai.model", r.Model); Settings.Set("ai.url", r.Url); }
    static void Remove(Route r) { bool was = InUse(r); File.Delete(KeyFor(r.Id)); All.Remove(r); Write(); if (was) Use(All.FirstOrDefault() ?? new Route()); }
    // a name out of the address: router.example.id is Example
    internal static string Called(string url)
    {
        Uri u; if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return "Router"; IPAddress a; if (u.IsLoopback) return "This PC"; if (IPAddress.TryParse(u.Host, out a)) return u.Host; var p = u.Host.Split('.'); string n = p.Length < 2 ? p[0] : p.Length > 2 && p[p.Length - 2].Length <= 3 ? p[p.Length - 3] : p[p.Length - 2]; return char.ToUpper(n[0]) + n.Substring(1);
    }
    static string KeyFor(string id) { return Path.Combine(Settings.DataDir, id.Length == 0 ? "router.key" : "router-" + id + ".key"); }
    static string KeyFile { get { return KeyFor(Settings.Get("ai.now", "")); } }
    static readonly byte[] salt = Encoding.ASCII.GetBytes("G-Notch router");

    public static string Address { get { return Settings.Get("ai.url", ""); } }
    public static bool On { get { return Address.Length > 0; } }
    // the key is locked with your Windows account, and never in the settings file
    static string Key { get { return KeyIn(KeyFile); } }
    static string KeyIn(string file) { try { return File.Exists(file) ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), salt, DataProtectionScope.CurrentUser)) : ""; } catch (Exception e) { App.Log("router: the key can't be read, " + e.GetType().Name); return ""; } }
    static void Keep(string key, string file = null) { file = file ?? KeyFile; key = key.Trim(); if (key.Length == 0) File.Delete(file); else File.WriteAllBytes(file, ProtectedData.Protect(Encoding.UTF8.GetBytes(key), salt, DataProtectionScope.CurrentUser)); }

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
    internal static string Body(string model, string system, string words, string picture = null, Dictionary<string, object> more = null)
    {
        var d = new Dictionary<string, object>(); if (model.Length > 0) d["model"] = model; object said = words; if (picture != null) said = new object[] { new { type = "text", text = words }, new { type = "image_url", image_url = new { url = "data:image/jpeg;base64," + picture } } };
        d["messages"] = new object[] { new { role = "system", content = system }, new { role = "user", content = said } }; d["stream"] = false; if (more != null) foreach (var x in more) d[x.Key] = x.Value; return new JavaScriptSerializer { MaxJsonLength = 1 << 24 }.Serialize(d);
    }
    // models that think for a long time before each answer are told not to: a click needs no essay
    internal static Dictionary<string, object> Quick(string url, string model)
    {
        string m = model.ToLowerInvariant(); if (url.Contains("openrouter.ai")) return new Dictionary<string, object> { { "reasoning", new { effort = "low" } } }; if (m.Contains("glm")) return new Dictionary<string, object> { { "thinking", new { type = "disabled" } } }; if (Regex.IsMatch(m, @"(^|/)(gpt-[5-9]|o\d)")) return new Dictionary<string, object> { { "reasoning_effort", "low" } }; return null;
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

    public static Task<Reply> Ask(string words) { string url = Address, model = Settings.Get("ai.model", ""), key = Key, about = Task_; return Task.Run(() => Split(Talk(url, key, model, about, words, null, 25000))); }
    // the same address for something else to ask: the bare answer
    public static Task<string> Raw(string about, string words, int ms, string picture = null) { string url = Address, model = Settings.Get("ai.model", ""), key = Key; return Task.Run(() => Talk(url, key, model, about, words, picture, ms)); }
    static readonly HashSet<string> plain = new HashSet<string>(), blind = new HashSet<string>(); static readonly Dictionary<string, double> took = new Dictionary<string, double>();
    internal static bool Sees { get { lock (took) return !blind.Contains(Address + "|" + Settings.Get("ai.model", "")); } }
    static string Usual(Route r) { double s; lock (took) return took.TryGetValue(r.Url + "|" + r.Model, out s) ? "answers in about " + s.ToString("0.0") + " s" : ""; }
    // some services refuse what they don't know, a picture or the word about thinking: then it is asked again without, and remembered until G-Notch starts again
    internal static string Talk(string url, string key, string model, string about, string words, string picture, int ms)
    {
        string id = url + "|" + model; var more = Quick(url, model); bool q, p; lock (took) { q = more != null && !plain.Contains(id); p = picture != null && !blind.Contains(id); } var ways = new List<bool[]> { new[] { q, p } }; if (p) ways.Add(new[] { q, false }); if (q && p) ways.Add(new[] { false, true }); if (q) ways.Add(new[] { false, false });
        bool twice = false; for (int i = 0; ; i++)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); string t; try { t = Post(url, key, Body(model, about, words, ways[i][1] ? picture : null, ways[i][0] ? more : null), ms); }
            catch (Problem e)
            {
                if (!twice && e.Code >= 502 && e.Code <= 504) { twice = true; System.Threading.Thread.Sleep(1200); i--; continue; }   /* the router lost the AI behind it for a moment: not a reason to give up a task half done */
                if (i + 1 < ways.Count && (e.Code == 400 || e.Code == 415 || e.Code == 422 || e.Code == 404 && ways[i][1])) continue; throw;
            }
            double s = clock.ElapsedMilliseconds / 1000.0, was; lock (took) { if (q && !ways[i][0]) plain.Add(id); if (p && !ways[i][1]) blind.Add(id); took[id] = took.TryGetValue(id, out was) ? was * .6 + s * .4 : s; } App.Log("router: answered after " + s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s" + (ways[i][1] ? ", with a picture" : "")); return t;
        }
    }
    internal static Reply Send(string url, string key, string body) { return Split(Post(url, key, body, 25000)); }
    static string Post(string url, string key, string body, int ms)
    {
        var q = (HttpWebRequest)WebRequest.Create(url + "/chat/completions"); q.Method = "POST"; q.ContentType = "application/json"; q.UserAgent = "G-Notch"; q.Timeout = q.ReadWriteTimeout = ms; q.ServicePoint.Expect100Continue = false; q.ServicePoint.ConnectionLimit = 8;   /* several tasks ask at once; else only two would */
        q.AllowAutoRedirect = false;   // the key goes to the address you typed and nowhere else
        try
        {
            if (key.Length > 0) q.Headers["Authorization"] = "Bearer " + key; var b = Encoding.UTF8.GetBytes(body); using (var o = q.GetRequestStream()) o.Write(b, 0, b.Length);
            using (var r = (HttpWebResponse)q.GetResponse()) { if ((int)r.StatusCode >= 300) throw new Problem("The router sends to another address: type that one"); return Content(Text(r)); }
        }
        catch (WebException e)
        {
            var r = e.Response as HttpWebResponse; if (r == null) throw new Problem(e.Status == WebExceptionStatus.Timeout ? "The router takes too long" : "The router can't be reached"); int code = (int)r.StatusCode; App.Log("router: " + code); string more = ""; using (r) try { var d = new JavaScriptSerializer().DeserializeObject(Text(r)); object x = Under(d, "error") ?? Under(d, "message") ?? Under(d, "detail"); more = Line(x as string ?? Under(x, "message")); } catch (Exception) { }
            if (more.Length > 110) more = more.Substring(0, 109) + "\u2026"; throw new Problem(code == 401 || code == 403 ? "The router doesn't accept the API key" : code == 404 ? "Nothing there: check the base URL and the model" : code == 402 ? "No credit left at the router" : code == 429 ? "The router says: too many requests" : more.Length > 0 ? more : "The router answers with error " + code, code);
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
    public static void Page(StackPanel p) { var host = new StackPanel(); p.Children.Add(host); Draw(host, On && !All.Any(InUse) ? "" : null, false); }
    // open: the id of the one whose details are shown. adding: an empty one stands below
    static void Draw(StackPanel host, string open, bool adding)
    {
        host.Children.Clear(); host.Children.Add(Set.Head("Your own AI")); if (All.Count == 0) adding = true;
        foreach (var x in All.ToList())
        {
            var r = x; bool now = InUse(r), wide = open == r.Id; var c = Set.Card(host); var arrow = UI.Glyph("\uE70D", 11, Skin.Text); arrow.Margin = new Thickness(9); arrow.RenderTransformOrigin = new Point(.5, .5); arrow.RenderTransform = new System.Windows.Media.RotateTransform(wide ? 180 : 0);
            var use = now ? (UIElement)new TextBlock { Text = "In use", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Skin.Soft, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) } : Set.Button("Use", () => { Use(r); Draw(host, open, false); }); var tip = Set.Press(arrow, 10, () => Draw(host, wide ? null : r.Id, false), wide ? "Close" : "Details"); Hands.Call(tip, (wide ? "Close " : "Details of ") + r.Name);
            Set.Row(c, r.Name, string.Join(" \u00B7 ", new[] { r.Model.Length > 0 ? r.Model : "the router chooses the model", new Uri(r.Url).Host, Usual(r) }.Where(s => s.Length > 0)), Set.Side(use, tip)); if (wide) Form(host, c, r, false);
        }
        if (adding) { var c = Set.Card(host); if (All.Count > 0) Set.Row(c, "New router", "The others stay as they are.", Set.Button("Cancel", () => Draw(host, null, false))); Form(host, c, new Route { Id = All.Count == 0 && !File.Exists(KeyFor("")) ? "" : Guid.NewGuid().ToString("N").Substring(0, 8) }, true); }
        else { var add = Set.Press(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 9, 16, 9), Children = { UI.Glyph("\uE710", 13, Skin.Text), new TextBlock { Text = "Add a router", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Skin.Text, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } } }, 12, () => Draw(host, null, true), null); add.Background = Skin.Line; add.HorizontalAlignment = HorizontalAlignment.Left; add.Margin = new Thickness(0, 0, 0, 14); Hands.Call(add, "Add a router"); host.Children.Add(add); }
        var k = Set.Card(host); string to = On ? new Uri(Address).Host : "your AI";
        Set.SwitchRow(k, "Let it see and use the window in front", "For what G-Notch can't do itself: \u201CReply that I'm late\u201D, \u201CType hello in the search box\u201D. The text and buttons of the window in front go to " + to + ", step by step, never what is in a password field. Before it sends, buys, deletes or agrees to anything, G-Notch asks you.", "ai.screen", Settings.Bool("ai.screen", false));
        Set.SwitchRow(k, "Also show it a picture of that window", "For what has no text: pictures, games, drawn buttons. It then clicks at a place in the picture. Password fields are blacked out. Only an AI that can see pictures has use for it, and answers take longer.", "ai.eyes", Settings.Bool("ai.eyes", false));
        host.Children.Add(Set.Note("G-Notch does what it knows by itself, as before. Only what it doesn't know goes to the router in use: the words, never the sound or your files, and your screen only with the switches above. In hands-free mode that is everything said near the microphone that isn't an order. Your service may charge for it."));
    }
    static void Form(StackPanel host, StackPanel c, Route r, bool fresh)
    {
        string file = KeyFor(r.Id); var says = Set.T("", 12.5, false, Skin.Soft); says.VerticalAlignment = VerticalAlignment.Center; says.MaxWidth = 300; says.Margin = new Thickness(0, 0, 10, 0);
        var name = Set.Input("From the address", r.Name, 270); var nb = Set.Box(name); nb.MaxLength = 40; Set.Row(c, "Name", "What you want to call it.", name);
        var url = Set.Input("https://openrouter.ai/api/v1", r.Url, 270); var ub = Set.Box(url); ub.MaxLength = 300; Set.Row(c, "Base URL", "Of your router or AI service. Anything that works like OpenAI's: OpenRouter, LiteLLM, Ollama, LM Studio.", url);
        bool has = !fresh && File.Exists(file); var key = Set.Secret(has ? "Saved" : "sk-\u2026", 270); var kb = (PasswordBox)key.Tag; kb.MaxLength = 1000; Border forget = null; forget = Set.Button("Forget", () => { Keep("", file); kb.Clear(); forget.Visibility = Visibility.Collapsed; says.Text = "The key is deleted"; }); forget.Margin = new Thickness(8, 0, 0, 0); forget.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        Set.Row(c, "API key", "Locked with your Windows account, on this PC only. One on this PC, like Ollama, needs none.", new StackPanel { Orientation = Orientation.Horizontal, Children = { key, forget } });
        var model = Set.Input("Optional", r.Model, 270); var mb = Set.Box(model); mb.MaxLength = 200; Set.Row(c, "Model", "Its name or ID at the router. Empty: the router chooses, if it can.", model);
        Func<bool> changed = () => ub.Text.Trim() != r.Url || kb.Password.Length > 0 || mb.Text.Trim() != r.Model || nb.Text.Trim() != r.Name;
        Func<bool> keep = () =>
        {
            string why, a = Tidy(ub.Text, out why); if (a == null || a.Length == 0) { says.Text = why ?? "Type a base URL first"; return false; } bool now = fresh || InUse(r), moved = !fresh && r.Url.Length > 0 && !Host(a).Equals(Host(r.Url), StringComparison.OrdinalIgnoreCase);
            if (kb.Password.Trim().Length > 0) try { Keep(kb.Password, file); kb.Clear(); forget.Visibility = Visibility.Visible; } catch (Exception e) { App.Log("router: " + e.Message); says.Text = "The key can't be saved"; return false; }
            else if (moved && File.Exists(file)) { Keep("", file); forget.Visibility = Visibility.Collapsed; says.Text = "Another address: type its key"; }   // a key is never sent to a place it was not typed for
            string n = nb.Text.Trim(); if (n.Length == 0 || moved && n == Called(r.Url)) n = Called(a); r.Name = nb.Text = n; r.Url = ub.Text = a; r.Model = mb.Text = mb.Text.Trim(); if (!All.Contains(r)) All.Add(r); Write(); if (now) Use(r); if (!moved) says.Text = "Saved"; return true;
        };
        if (!fresh) foreach (Control x in new Control[] { nb, ub, kb, mb }) { x.LostKeyboardFocus += (s, e) => { if (changed()) keep(); }; x.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) keep(); }; }
        if (fresh) { Set.Row(c, "Save", "It is used from then on. You can change back at any time.", new StackPanel { Orientation = Orientation.Horizontal, Children = { says, Set.Side(Set.Button("Save", () => { if (keep()) Draw(host, r.Id, false); }, true)) } }); return; }
        bool busy = false; var test = Set.Button("Test", async () =>
        {
            if (busy || changed() && !keep()) return; busy = true; says.Text = "Asking\u2026"; string url_ = r.Url, model_ = r.Model, key_ = KeyIn(file), about = Task_; var w = System.Diagnostics.Stopwatch.StartNew(); try { await Task.Run(() => Split(Talk(url_, key_, model_, about, "Say hello in three words.", null, 25000))); says.Text = "It works, " + (w.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s"; } catch (Exception e) { says.Text = Why(e); } finally { busy = false; }
        }, true); test.Margin = new Thickness(0);
        Set.Row(c, "Try it", "Asks it one short question and tells how long it took.", new StackPanel { Orientation = Orientation.Horizontal, Children = { says, test } });
        Border gone = null; bool sure = false; gone = Set.Button("Remove", () => { if (!sure) { sure = true; ((TextBlock)gone.Child).Text = "Really remove it?"; return; } Remove(r); Draw(host, null, false); }); Set.Row(c, "Remove this router", "With its key.", gone);
    }
    static string Host(string url) { Uri u; return Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Host : ""; }

    internal static void Test(Action<string, bool> check)
    {
        check("router: a slow answer is named, a quick one not", Slow("Aurora", 3) == null && Slow("Aurora", 12) == "Waiting for Aurora, 12 s");
        string why; check("router: the base address as people type it", Tidy(" https://openrouter.ai/api/v1/ ", out why) == "https://openrouter.ai/api/v1" && Tidy("https://a.b/v1/chat/completions", out why) == "https://a.b/v1" && Tidy("openrouter.ai/api/v1", out why) == "https://openrouter.ai/api/v1" && Tidy("localhost:11434/v1", out why) == "http://localhost:11434/v1" && Tidy("", out why) == "" && Tidy("http://192.168.1.5:4000", out why) != null);
        check("router: no key over an open line, and no nonsense", new[] { "http://example.com/v1", "http://172.40.0.1/v1", "ftp://a.b", "https://", "https://me:pw@a.b/v1", "file:///c:/x" }.All(x => Tidy(x, out why) == null && why != null));
        Func<string, string> r = t => { var a = Read(new JavaScriptSerializer().Serialize(new { choices = new[] { new { message = new { content = t } } } })); return a.Say + "|" + a.Do; };
        check("router: its answer, with or without wrapping", r("{\"say\":\"Hi\",\"do\":\"open chrome\"}") == "Hi|open chrome" && r("```json\n{\"do\": \"mute\"}\n```") == "|mute" && r("<think>{\"do\":\"x\"}</think> Just **words**") == "Just words|" && r("{\"say\": null, \"do\": \"volume up\"}") == "|volume up" && Body("", "s", "w").IndexOf("model") < 0 && Body("a/b", "s", "w").Contains("\"model\":\"a/b\""));
        check("router: saved ones come back as they were, and nonsense doesn't", Parse(new[] { Line_(new Route { Id = "ab12", Name = "My\tRouter", Url = "https://a.b/v1", Model = "m" }), "x", "../k\tn\thttps://a.b\tm", "ab12\tagain\thttps://a.b\tm" }).Select(x => x.Id + x.Name + x.Model).SequenceEqual(new[] { "ab12My Routerm" }) && Called("https://router.example.id/v1") == "Example" && Called("https://api.foo.co.uk/v1") == "Foo" && Called("http://localhost:11434/v1") == "This PC" && KeyFor("") != KeyFor("ab12"));
        string got = null; int code = 200, asked = 0; string back = "{\"choices\":[{\"message\":{\"content\":\"{\\\"say\\\":\\\"\u0928\u092E\u0938\u094D\u0924\u0947\\\",\\\"do\\\":\\\"\\\"}\"}}]}"; Http h = null; int port = 0; for (int i = 0; i < 20 && h == null; i++) try { var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); l.Start(); port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); h = new Http(IPAddress.Loopback, port, "router test", (q, a) => { asked++; string k; q.Head.TryGetValue("Authorization", out k); got = q.Method + " " + q.Path + " " + k + " " + q.Text(); var x = Http.Res.Of(back, "application/json"); x.Code = code; if (code == 302) x.Extra = "Location: http://127.0.0.1:" + port + "/other\r\n"; return x; }); } catch (System.Net.Sockets.SocketException) { }
        Func<string> send = () => { try { var a = Send("http://127.0.0.1:" + port + "/v1", "k-1", Body("m", "s", "hello")); return a.Say; } catch (Exception e) { return "! " + Why(e); } };
        try { string ok = send(); check("router: asks the right place, with the key, and reads other scripts", ok == "\u0928\u092E\u0938\u094D\u0924\u0947" && got.Contains("/v1/chat/completions Bearer k-1 {") && got.StartsWith("POST")); code = 401; string no = send(); code = 400; back = "{\"error\":{\"message\":\"model is required\"}}"; string need = send(); code = 302; asked = 0; string moved = send(); check("router: says what is wrong, and never takes the key to another address (" + no + ", " + need + ", " + moved + ")", no.Contains("API key") && need == "! model is required" && moved.Contains("another address") && asked == 1); }
        finally { h.Stop(); }
        { var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); l.Start(); port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); } int n = 0; string ways = ""; h = new Http(IPAddress.Loopback, port, "router test", (q, a) => { n++; string t = q.Text(); bool pic = t.Contains("image_url"), think = t.Contains("thinking"); ways += (pic ? "p" : "") + (think ? "t" : "") + " "; var x = Http.Res.Of(pic ? "{\"error\":\"no pictures\"}" : "{\"choices\":[{\"message\":{\"content\":\"fine\"}}]}", "application/json"); x.Code = n == 1 ? 502 : pic ? 400 : 200; return x; });
        try { string u = "http://127.0.0.1:" + port + "/v1", one = Talk(u, "", "glm-x", "s", "w", "QUJD", 5000), two = Talk(u, "", "glm-x", "s", "w", "QUJD", 5000); check("router: an AI that can't see is asked again without the picture, once, and a 502 is tried again (" + ways.Trim() + ")", one == "fine" && two == "fine" && ways == "pt pt t t "); } finally { h.Stop(); }
        { var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0); l.Start(); port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); } check("router: nobody there", Regex.IsMatch(send(), "reached|too long"));
        bool had = File.Exists(KeyFile); if (!had) { Keep("sk-test"); bool there = Key == "sk-test" && !Encoding.UTF8.GetString(File.ReadAllBytes(KeyFile)).Contains("sk-test"); Keep(""); check("router: the key is locked on the disk, and gone when deleted", there && !File.Exists(KeyFile) && Key == ""); }
    }
}
